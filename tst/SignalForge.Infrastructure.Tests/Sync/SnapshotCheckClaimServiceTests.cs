using FluentAssertions;
using SignalForge.Application.Sync;
using Xunit;

namespace SignalForge.Infrastructure.Tests.Sync;

public sealed class SnapshotCheckClaimServiceTests
{
    [Fact]
    public async Task TryClaimAsync_FetchDecision_ReturnsLeaseTokenAndExpiry()
    {
        var now = new DateTimeOffset(2026, 12, 24, 9, 0, 0, TimeSpan.Zero);
        var decision = new SnapshotCheckDecision(
            new SnapshotCheckScope("source-a", "prices", "issuer-1", "2026-12-23"),
            SnapshotCheckAction.Fetch,
            SnapshotCheckReason.NeverChecked,
            null);
        var store = new RecordingClaimStore(decision);
        var service = new SnapshotCheckClaimService(store, new FixedTimeProvider(now));

        var result = await service.TryClaimAsync(decision.Scope, TimeSpan.FromMinutes(2), CancellationToken.None);

        result.Decision.Should().Be(decision);
        result.ClaimToken.Should().NotBeNull().And.NotBe(Guid.Empty);
        result.LeaseExpiresAt.Should().Be(now.AddMinutes(2));
        store.Scope.Should().Be(decision.Scope);
        store.LeaseExpiresAt.Should().Be(now.AddMinutes(2));
    }

    [Fact]
    public async Task TryClaimAsync_NonFetchDecision_ReturnsNoClaimToken()
    {
        var now = new DateTimeOffset(2026, 12, 24, 9, 0, 0, TimeSpan.Zero);
        var decision = new SnapshotCheckDecision(
            new SnapshotCheckScope("source-a", "prices", "issuer-1", "2026-12-23"),
            SnapshotCheckAction.Wait,
            SnapshotCheckReason.Pending,
            now.AddMinutes(1));
        var service = new SnapshotCheckClaimService(new RecordingClaimStore(decision), new FixedTimeProvider(now));

        var result = await service.TryClaimAsync(decision.Scope, TimeSpan.FromMinutes(2), CancellationToken.None);

        result.ClaimToken.Should().BeNull();
        result.LeaseExpiresAt.Should().BeNull();
    }

    [Fact]
    public async Task TryClaimAsync_NonPositiveLease_RejectsBeforeStoreCall()
    {
        var service = new SnapshotCheckClaimService(new RecordingClaimStore(null), new FixedTimeProvider(DateTimeOffset.UtcNow));
        var scope = new SnapshotCheckScope("source-a", "prices", "issuer-1", "2026-12-23");

        var action = () => service.TryClaimAsync(scope, TimeSpan.Zero, CancellationToken.None);

        await action.Should().ThrowAsync<ArgumentOutOfRangeException>();
    }

    private sealed class FixedTimeProvider(DateTimeOffset CurrentTime) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => CurrentTime;
    }

    private sealed class RecordingClaimStore(SnapshotCheckDecision? Decision) : ISnapshotCheckClaimStore
    {
        public SnapshotCheckScope? Scope { get; private set; }
        public DateTimeOffset? LeaseExpiresAt { get; private set; }

        public Task<SnapshotCheckDecision> TryClaimAsync(
            SnapshotCheckScope scope,
            Guid claimToken,
            DateTimeOffset now,
            DateTimeOffset leaseExpiresAt,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Scope = scope;
            LeaseExpiresAt = leaseExpiresAt;
            return Task.FromResult(Decision!);
        }
    }
}
