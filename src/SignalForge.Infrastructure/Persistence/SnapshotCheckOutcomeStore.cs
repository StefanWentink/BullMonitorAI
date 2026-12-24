using System.Data;
using Microsoft.EntityFrameworkCore;
using SignalForge.Application.Sync;

namespace SignalForge.Infrastructure.Persistence;

internal sealed class SnapshotCheckOutcomeStore(IDbContextFactory<SignalForgeDbContext> ContextFactory) : ISnapshotCheckOutcomeStore
{
    public async Task PersistAsync(
        SnapshotCheckScope scope,
        Guid claimToken,
        SnapshotCheckOutcome outcome,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(outcome);
        if (claimToken == Guid.Empty)
        {
            throw new ArgumentException("A non-empty claim token is required.", nameof(claimToken));
        }

        SnapshotCheckOutcomeRules.Validate(outcome);
        if (outcome.CompletedAt > now)
        {
            throw new ArgumentException("Outcome completion time cannot be in the future.", nameof(outcome));
        }

        var scopeKeyHash = scope.GetStableKeyHash();
        await using var context = await ContextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

        var record = await context.SnapshotCoverage
            .FromSqlInterpolated($"SELECT * FROM [dbo].[SnapshotCoverage] WITH (UPDLOCK, HOLDLOCK) WHERE [ScopeKeyHash] = {scopeKeyHash}")
            .SingleOrDefaultAsync(cancellationToken);
        if (record is null)
        {
            throw new InvalidOperationException("Snapshot outcome cannot be persisted because its coverage claim does not exist.");
        }

        ApplyOutcome(record, scope, claimToken, outcome, now);
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    internal static void ApplyOutcome(
        SnapshotCoverageRecord record,
        SnapshotCheckScope scope,
        Guid claimToken,
        SnapshotCheckOutcome outcome,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(record);
        SnapshotCheckOutcomeRules.Validate(outcome);
        if (outcome.CompletedAt > now)
        {
            throw new ArgumentException("Outcome completion time cannot be in the future.", nameof(outcome));
        }

        SnapshotCheckStateReader.ToState(record, scope);
        if (record.ClaimToken != claimToken || record.ClaimExpiresAt is null || record.ClaimExpiresAt <= now)
        {
            throw new InvalidOperationException("Snapshot outcome cannot be persisted because the claim is missing, expired, or owned by another caller.");
        }

        if (outcome.CompletedAt < record.LastAttemptAt)
        {
            throw new ArgumentException("Outcome completion time cannot precede the claimed attempt.", nameof(outcome));
        }

        record.Status = outcome.Status;
        record.LastAttemptAt = outcome.CompletedAt;
        record.ExpectedItemCount = outcome.ExpectedItemCount;
        record.ValidatedItemCount = outcome.ValidatedItemCount;
        record.RetryNotBefore = outcome.RetryNotBefore;
        record.ErrorCode = outcome.ErrorCode;
        if (outcome.Status is SnapshotCheckStatus.ValidatedComplete or SnapshotCheckStatus.ValidatedEmpty)
        {
            record.LastSuccessfulCheckAt = outcome.CompletedAt;
            record.NextDueAt = outcome.NextDueAt;
        }

        record.ClaimToken = null;
        record.ClaimExpiresAt = null;
    }
}
