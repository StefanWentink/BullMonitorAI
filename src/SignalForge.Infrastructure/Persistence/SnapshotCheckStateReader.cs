using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using SignalForge.Application.Sync;

namespace SignalForge.Infrastructure.Persistence;

internal sealed class SnapshotCheckStateReader(IDbContextFactory<SignalForgeDbContext> ContextFactory) : ISnapshotCheckStateReader
{
    private const int MaximumScopesPerQuery = 128;

    public async Task<IReadOnlyList<SnapshotCheckState>> ReadAsync(
        IReadOnlyCollection<SnapshotCheckScope> scopes,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(scopes);
        if (scopes.Any(scope => scope is null))
        {
            throw new ArgumentException("Snapshot scopes cannot contain null entries.", nameof(scopes));
        }

        if (scopes.Count == 0)
        {
            return Array.Empty<SnapshotCheckState>();
        }

        var hashes = scopes.Select(scope => Convert.ToHexString(scope.GetStableKeyHash())).ToArray();
        if (hashes.Distinct(StringComparer.Ordinal).Count() != hashes.Length)
        {
            throw new ArgumentException("Requested snapshot scopes must have distinct stable hashes.", nameof(scopes));
        }

        var states = new List<SnapshotCheckState>();
        await using var context = await ContextFactory.CreateDbContextAsync(cancellationToken);
        foreach (var scopeBatch in scopes.Chunk(MaximumScopesPerQuery))
        {
            var requestedByHash = scopeBatch.ToDictionary(
                scope => Convert.ToHexString(scope.GetStableKeyHash()),
                StringComparer.Ordinal);
            var predicate = BuildHashPredicate(scopeBatch.Select(scope => scope.GetStableKeyHash()).ToArray());
            var records = await context.SnapshotCoverage
                .AsNoTracking()
                .Where(predicate)
                .ToListAsync(cancellationToken);

            foreach (var record in records)
            {
                var hash = Convert.ToHexString(record.ScopeKeyHash);
                if (!requestedByHash.TryGetValue(hash, out var requestedScope))
                {
                    throw new InvalidOperationException("Snapshot coverage query returned an unrequested scope hash.");
                }

                states.Add(ToState(record, requestedScope));
            }
        }

        return Array.AsReadOnly(states.ToArray());
    }

    internal static Expression<Func<SnapshotCoverageRecord, bool>> BuildHashPredicate(IReadOnlyList<byte[]> hashes)
    {
        ArgumentNullException.ThrowIfNull(hashes);
        if (hashes.Count == 0 || hashes.Any(hash => hash is null || hash.Length != 32))
        {
            throw new ArgumentException("At least one valid 32-byte scope hash is required.", nameof(hashes));
        }

        var parameter = Expression.Parameter(typeof(SnapshotCoverageRecord), "coverage");
        var hashProperty = Expression.Property(parameter, nameof(SnapshotCoverageRecord.ScopeKeyHash));
        var predicate = hashes
            .Select(hash => (Expression)Expression.Equal(
                hashProperty,
                Expression.Property(Expression.Constant(new HashParameter(hash)), nameof(HashParameter.Value))))
            .Aggregate(Expression.OrElse);
        return Expression.Lambda<Func<SnapshotCoverageRecord, bool>>(predicate, parameter);
    }

    internal static SnapshotCheckState ToState(SnapshotCoverageRecord record, SnapshotCheckScope requestedScope)
    {
        if (!string.Equals(record.Source, requestedScope.Source, StringComparison.Ordinal) ||
            !string.Equals(record.Dataset, requestedScope.Dataset, StringComparison.Ordinal) ||
            !string.Equals(record.Entity, requestedScope.Entity, StringComparison.Ordinal) ||
            !string.Equals(record.Scope, requestedScope.Scope, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Snapshot coverage hash matched different stored scope components.");
        }

        if (!record.ScopeKeyHash.AsSpan().SequenceEqual(requestedScope.GetStableKeyHash()))
        {
            throw new InvalidOperationException("Snapshot coverage record hash does not match its stored scope components.");
        }

        return new SnapshotCheckState(
            requestedScope,
            record.Status,
            record.LastSuccessfulCheckAt,
            record.NextDueAt,
            record.RetryNotBefore,
            record.ClaimExpiresAt);
    }

    private sealed record HashParameter(byte[] Value);
}
