using FluentAssertions;
using SignalForge.Application.Sync;
using Xunit;

namespace SignalForge.Infrastructure.Tests.Sync;

public sealed class SnapshotCheckOutcomeServiceTests
{
    private static readonly DateTimeOffset CurrentTime = new(2026, 12, 24, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task PersistAsync_ValidatedComplete_DelegatesOutcomeAndCurrentTime()
    {
        var store = new RecordingOutcomeStore();
        var service = new SnapshotCheckOutcomeService(store, new FixedTimeProvider(CurrentTime));
        var scope = new SnapshotCheckScope("source-a", "prices", "issuer-1", "2026-12-23");
        var outcome = new SnapshotCheckOutcome(
            SnapshotCheckStatus.ValidatedComplete,
            CurrentTime.AddMinutes(-1),
            CurrentTime.AddDays(1),
            ExpectedItemCount: 10,
            ValidatedItemCount: 10);
        var claimToken = Guid.NewGuid();

        await service.PersistAsync(scope, claimToken, outcome, CancellationToken.None);

        store.Scope.Should().Be(scope);
        store.ClaimToken.Should().Be(claimToken);
        store.Outcome.Should().Be(outcome);
        store.PersistedAt.Should().Be(CurrentTime);
    }

    [Fact]
    public async Task PersistAsync_ValidatedEmpty_RequiresExplicitZeroCount()
    {
        var store = new RecordingOutcomeStore();
        var service = new SnapshotCheckOutcomeService(store, new FixedTimeProvider(CurrentTime));
        var scope = new SnapshotCheckScope("source-a", "events", "issuer-1", "current");
        var outcome = new SnapshotCheckOutcome(SnapshotCheckStatus.ValidatedEmpty, CurrentTime, CurrentTime.AddHours(1));

        var action = () => service.PersistAsync(scope, Guid.NewGuid(), outcome, CancellationToken.None);

        await action.Should().ThrowAsync<ArgumentException>().WithMessage("*explicitly report zero*");
        store.Outcome.Should().BeNull();
    }

    [Fact]
    public async Task PersistAsync_FailedWithoutErrorCode_RejectsRatherThanPersistAmbiguousFailure()
    {
        var store = new RecordingOutcomeStore();
        var service = new SnapshotCheckOutcomeService(store, new FixedTimeProvider(CurrentTime));
        var scope = new SnapshotCheckScope("source-a", "prices", "issuer-1", "2026-12-23");
        var outcome = new SnapshotCheckOutcome(SnapshotCheckStatus.Failed, CurrentTime);

        var action = () => service.PersistAsync(scope, Guid.NewGuid(), outcome, CancellationToken.None);

        await action.Should().ThrowAsync<ArgumentException>().WithMessage("*require an error code*");
        store.Outcome.Should().BeNull();
    }

    [Fact]
    public async Task PersistAsync_FutureCompletion_RejectsWithoutCallingStore()
    {
        var store = new RecordingOutcomeStore();
        var service = new SnapshotCheckOutcomeService(store, new FixedTimeProvider(CurrentTime));
        var scope = new SnapshotCheckScope("source-a", "prices", "issuer-1", "2026-12-23");
        var outcome = new SnapshotCheckOutcome(SnapshotCheckStatus.Failed, CurrentTime.AddSeconds(1), ErrorCode: "SourceUnavailable");

        var action = () => service.PersistAsync(scope, Guid.NewGuid(), outcome, CancellationToken.None);

        await action.Should().ThrowAsync<ArgumentException>().WithMessage("*cannot be in the future*");
        store.Outcome.Should().BeNull();
    }

    [Fact]
    public async Task PersistAsync_PendingStatus_RejectsWithoutCallingStore()
    {
        var store = new RecordingOutcomeStore();
        var service = new SnapshotCheckOutcomeService(store, new FixedTimeProvider(CurrentTime));
        var scope = new SnapshotCheckScope("source-a", "prices", "issuer-1", "2026-12-23");
        var outcome = new SnapshotCheckOutcome(SnapshotCheckStatus.Pending, CurrentTime);

        var action = () => service.PersistAsync(scope, Guid.NewGuid(), outcome, CancellationToken.None);

        await action.Should().ThrowAsync<ArgumentOutOfRangeException>();
        store.Outcome.Should().BeNull();
    }

    private sealed class RecordingOutcomeStore : ISnapshotCheckOutcomeStore
    {
        public SnapshotCheckScope? Scope { get; private set; }
        public Guid ClaimToken { get; private set; }
        public SnapshotCheckOutcome? Outcome { get; private set; }
        public DateTimeOffset? PersistedAt { get; private set; }

        public Task PersistAsync(
            SnapshotCheckScope scope,
            Guid claimToken,
            SnapshotCheckOutcome outcome,
            DateTimeOffset now,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Scope = scope;
            ClaimToken = claimToken;
            Outcome = outcome;
            PersistedAt = now;
            return Task.CompletedTask;
        }
    }

    private sealed class FixedTimeProvider(DateTimeOffset CurrentTime) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => CurrentTime;
    }
}
