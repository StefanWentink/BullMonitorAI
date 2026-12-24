using System.Data;
using Microsoft.EntityFrameworkCore;
using SignalForge.Application.Sync;

namespace SignalForge.Infrastructure.Persistence;

internal sealed class SnapshotCheckClaimStore(
    IDbContextFactory<SignalForgeDbContext> ContextFactory,
    ISnapshotCheckPlanner Planner) : ISnapshotCheckClaimStore
{
    public async Task<SnapshotCheckDecision> TryClaimAsync(
        SnapshotCheckScope scope,
        Guid claimToken,
        DateTimeOffset now,
        DateTimeOffset leaseExpiresAt,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(scope);
        if (claimToken == Guid.Empty)
        {
            throw new ArgumentException("A non-empty claim token is required.", nameof(claimToken));
        }

        if (leaseExpiresAt <= now)
        {
            throw new ArgumentOutOfRangeException(nameof(leaseExpiresAt), "Claim expiry must be later than the current time.");
        }

        var scopeKeyHash = scope.GetStableKeyHash();
        await using var context = await ContextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

        var record = await context.SnapshotCoverage
            .FromSqlInterpolated($"SELECT * FROM [dbo].[SnapshotCoverage] WITH (UPDLOCK, HOLDLOCK) WHERE [ScopeKeyHash] = {scopeKeyHash}")
            .SingleOrDefaultAsync(cancellationToken);
        var state = record is null ? null : SnapshotCheckStateReader.ToState(record, scope);
        var decision = Planner.Decide(scope, state, now);
        if (decision.Action != SnapshotCheckAction.Fetch)
        {
            await transaction.CommitAsync(cancellationToken);
            return decision;
        }

        if (record is null)
        {
            record = new SnapshotCoverageRecord
            {
                ScopeKeyHash = scopeKeyHash,
                Source = scope.Source,
                Dataset = scope.Dataset,
                Entity = scope.Entity,
                Scope = scope.Scope,
                Status = SnapshotCheckStatus.Pending,
                LastAttemptAt = now
            };
            context.SnapshotCoverage.Add(record);
        }

        record.LastAttemptAt = now;
        record.ClaimToken = claimToken;
        record.ClaimExpiresAt = leaseExpiresAt;
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return decision;
    }
}
