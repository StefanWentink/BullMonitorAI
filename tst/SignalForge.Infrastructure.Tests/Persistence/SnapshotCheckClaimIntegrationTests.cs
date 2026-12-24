using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SignalForge.Application.Sync;
using SignalForge.Infrastructure;
using SignalForge.Infrastructure.Persistence;
using Xunit;

namespace SignalForge.Infrastructure.Tests.Persistence;

public sealed class SnapshotCheckClaimIntegrationTests
{
    [SkippableFact]
    [Trait("Category", "Integration")]
    public async Task ClaimAndOutcome_ConcurrentCallers_OnlyOneFetchesAndOnlyOwnerCommits()
    {
        var connectionString = Environment.GetEnvironmentVariable("SIGNALFORGE_TEST_CONNECTION_STRING") ?? string.Empty;
        Skip.If(string.IsNullOrWhiteSpace(connectionString), "Set SIGNALFORGE_TEST_CONNECTION_STRING to an explicitly authorized SignalForge test database.");
        SignalForgeDatabaseTarget.Validate(connectionString);

        using var database = CreateDatabaseHarness(connectionString);
        var scope = CreateUniqueScope();
        try
        {
            await database.AssertScopeDoesNotExistAsync(scope);
            var owner = await database.RaceTwoClaimsAsync(scope);
            await database.PersistSuccessfulOutcomeAsync(scope, owner);
            await database.AssertFreshStateAndNoClaimAsync(scope);
            await database.AssertFreshClaimIsSkippedAsync(scope);
        }
        finally
        {
            await database.DeleteExactScopeAsync(scope);
        }
    }

    private static SnapshotClaimDatabaseHarness CreateDatabaseHarness(string connectionString)
    {
        var services = new ServiceCollection();
        services.AddSignalForgePersistence(connectionString);
        var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
        return new SnapshotClaimDatabaseHarness(provider);
    }

    private static SnapshotCheckScope CreateUniqueScope() =>
        new("integration-test", "snapshot-claim-lifecycle", $"issuer-{Guid.NewGuid():N}", "one-time-scope");

    private sealed class SnapshotClaimDatabaseHarness : IDisposable
    {
        private readonly ServiceProvider _provider;
        private readonly IDbContextFactory<SignalForgeDbContext> _contextFactory;
        private readonly ISnapshotCheckClaimStore _claimStore;
        private readonly ISnapshotCheckOutcomeStore _outcomeStore;
        private readonly DateTimeOffset _now = DateTimeOffset.UtcNow;

        public SnapshotClaimDatabaseHarness(ServiceProvider provider)
        {
            _provider = provider;
            _contextFactory = provider.GetRequiredService<IDbContextFactory<SignalForgeDbContext>>();
            _claimStore = provider.GetRequiredService<ISnapshotCheckClaimStore>();
            _outcomeStore = provider.GetRequiredService<ISnapshotCheckOutcomeStore>();
        }

        public void Dispose() => _provider.Dispose();

        public async Task AssertScopeDoesNotExistAsync(SnapshotCheckScope scope)
        {
            var scopeHash = scope.GetStableKeyHash();
            await using var context = await _contextFactory.CreateDbContextAsync();
            var collision = await context.SnapshotCoverage.AsNoTracking()
                .AnyAsync(record => record.ScopeKeyHash == scopeHash);
            collision.Should().BeFalse("the generated scope must not overwrite an existing coverage row");
        }

        public async Task<(Guid Token, SnapshotCheckDecision Decision)> RaceTwoClaimsAsync(SnapshotCheckScope scope)
        {
            var attempts = Enumerable.Range(0, 2)
                .Select(async _ =>
                {
                    var token = Guid.NewGuid();
                    var decision = await _claimStore.TryClaimAsync(
                        scope,
                        token,
                        _now,
                        _now.AddMinutes(2),
                        CancellationToken.None);
                    return (Token: token, Decision: decision);
                })
                .ToArray();
            var results = await Task.WhenAll(attempts);
            var owner = results.Should().ContainSingle(result => result.Decision.Action == SnapshotCheckAction.Fetch).Which;
            results.Should().ContainSingle(result => result.Decision.Action == SnapshotCheckAction.Wait);
            return owner;
        }

        public async Task PersistSuccessfulOutcomeAsync(SnapshotCheckScope scope, (Guid Token, SnapshotCheckDecision Decision) owner)
        {
            var outcome = new SnapshotCheckOutcome(
                SnapshotCheckStatus.ValidatedComplete,
                _now.AddSeconds(1),
                _now.AddDays(1),
                ExpectedItemCount: 1,
                ValidatedItemCount: 1);
            await _outcomeStore.PersistAsync(scope, owner.Token, outcome, _now.AddSeconds(2), CancellationToken.None);

            var staleWrite = () => _outcomeStore.PersistAsync(
                scope,
                owner.Token,
                new SnapshotCheckOutcome(SnapshotCheckStatus.Failed, _now.AddSeconds(1), ErrorCode: "StaleWrite"),
                _now.AddSeconds(2),
                CancellationToken.None);
            await staleWrite.Should().ThrowAsync<InvalidOperationException>()
                .WithMessage("*claim is missing, expired, or owned by another caller*");
        }

        public async Task AssertFreshStateAndNoClaimAsync(SnapshotCheckScope scope)
        {
            var scopeHash = scope.GetStableKeyHash();
            await using var context = await _contextFactory.CreateDbContextAsync();
            var record = await context.SnapshotCoverage.AsNoTracking()
                .SingleAsync(coverage => coverage.ScopeKeyHash == scopeHash);
            record.Status.Should().Be(SnapshotCheckStatus.ValidatedComplete);
            record.LastSuccessfulCheckAt.Should().Be(_now.AddSeconds(1));
            record.NextDueAt.Should().Be(_now.AddDays(1));
            record.ClaimToken.Should().BeNull();
            record.ClaimExpiresAt.Should().BeNull();
        }

        public async Task AssertFreshClaimIsSkippedAsync(SnapshotCheckScope scope)
        {
            var repeat = await _claimStore.TryClaimAsync(
                scope,
                Guid.NewGuid(),
                _now.AddMinutes(1),
                _now.AddMinutes(3),
                CancellationToken.None);
            repeat.Action.Should().Be(SnapshotCheckAction.SkipFresh);
        }

        public async Task DeleteExactScopeAsync(SnapshotCheckScope scope)
        {
            var scopeHash = scope.GetStableKeyHash();
            await using var context = await _contextFactory.CreateDbContextAsync();
            await context.SnapshotCoverage
                .Where(record => record.ScopeKeyHash == scopeHash &&
                    record.Source == scope.Source &&
                    record.Dataset == scope.Dataset &&
                    record.Entity == scope.Entity &&
                    record.Scope == scope.Scope)
                .ExecuteDeleteAsync();
        }
    }
}
