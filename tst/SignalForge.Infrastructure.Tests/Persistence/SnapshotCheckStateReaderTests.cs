using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using SignalForge.Application.Sync;
using SignalForge.Infrastructure.Persistence;
using Xunit;

namespace SignalForge.Infrastructure.Tests.Persistence;

public sealed class SnapshotCheckStateReaderTests
{
    [Fact]
    public async Task ReadAsync_DuplicateScope_RejectsBeforeOpeningDatabaseContext()
    {
        var scope = new SnapshotCheckScope("source-a", "prices", "issuer-1", "2026-12-23");
        var reader = new SnapshotCheckStateReader(null!);

        var action = () => reader.ReadAsync([scope, scope], CancellationToken.None);

        await action.Should().ThrowAsync<ArgumentException>().WithMessage("*distinct stable hashes*");
    }

    [Fact]
    public void BuildHashPredicate_GeneratesSqlForEachRequestedStableHash()
    {
        var scopes = new[]
        {
            new SnapshotCheckScope("source-a", "prices", "issuer-1", "2026-12-23"),
            new SnapshotCheckScope("source-a", "prices", "issuer-2", "2026-12-23")
        };
        using var context = CreateContext();
        var predicate = SnapshotCheckStateReader.BuildHashPredicate(scopes.Select(scope => scope.GetStableKeyHash()).ToArray());

        var sql = context.SnapshotCoverage.AsNoTracking().Where(predicate).ToQueryString();

        sql.Should().Contain("[ScopeKeyHash]");
        sql.Should().Contain("WHERE");
        sql.Should().Contain("OR");
        sql.Should().Contain("DECLARE @Value varbinary(32)");
    }

    [Fact]
    public void ToState_ExactStoredScope_ReturnsPersistedFreshnessState()
    {
        var scope = new SnapshotCheckScope("source-a", "quarterly-financials", "issuer-1", "all-available-quarters");
        var successfulAt = new DateTimeOffset(2026, 12, 24, 8, 0, 0, TimeSpan.Zero);
        var dueAt = successfulAt.AddDays(1);
        var claimExpiresAt = dueAt.AddMinutes(2);
        var record = new SnapshotCoverageRecord
        {
            ScopeKeyHash = scope.GetStableKeyHash(),
            Source = scope.Source,
            Dataset = scope.Dataset,
            Entity = scope.Entity,
            Scope = scope.Scope,
            Status = SnapshotCheckStatus.ValidatedComplete,
            LastAttemptAt = successfulAt,
            LastSuccessfulCheckAt = successfulAt,
            NextDueAt = dueAt,
            ClaimExpiresAt = claimExpiresAt
        };

        var state = SnapshotCheckStateReader.ToState(record, scope);

        state.Should().Be(new SnapshotCheckState(scope, SnapshotCheckStatus.ValidatedComplete, successfulAt, dueAt, null, claimExpiresAt));
    }

    [Fact]
    public void ToState_HashMatchWithDifferentScopeComponents_ThrowsInsteadOfTreatingAsMissing()
    {
        var requested = new SnapshotCheckScope("source-a", "prices", "issuer-1", "2026-12-23");
        var stored = new SnapshotCheckScope("source-a", "prices", "issuer-2", "2026-12-23");
        var record = new SnapshotCoverageRecord
        {
            ScopeKeyHash = requested.GetStableKeyHash(),
            Source = stored.Source,
            Dataset = stored.Dataset,
            Entity = stored.Entity,
            Scope = stored.Scope,
            Status = SnapshotCheckStatus.ValidatedComplete,
            LastAttemptAt = DateTimeOffset.UtcNow
        };

        var action = () => SnapshotCheckStateReader.ToState(record, requested);

        action.Should().Throw<InvalidOperationException>().WithMessage("*different stored scope components*");
    }

    [Fact]
    public void ToState_StoredHashDoesNotMatchItsComponents_Throws()
    {
        var requested = new SnapshotCheckScope("source-a", "prices", "issuer-1", "2026-12-23");
        var record = new SnapshotCoverageRecord
        {
            ScopeKeyHash = new byte[32],
            Source = requested.Source,
            Dataset = requested.Dataset,
            Entity = requested.Entity,
            Scope = requested.Scope,
            Status = SnapshotCheckStatus.ValidatedComplete,
            LastAttemptAt = DateTimeOffset.UtcNow
        };

        var action = () => SnapshotCheckStateReader.ToState(record, requested);

        action.Should().Throw<InvalidOperationException>().WithMessage("*hash does not match*");
    }

    private static SignalForgeDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<SignalForgeDbContext>()
            .UseSqlServer("Server=signalforge-test.invalid;Database=SignalForgeTest;Integrated Security=true;TrustServerCertificate=true")
            .Options;
        return new SignalForgeDbContext(options);
    }
}
