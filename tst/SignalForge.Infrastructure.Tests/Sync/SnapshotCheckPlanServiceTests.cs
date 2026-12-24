using FluentAssertions;
using SignalForge.Application.Sync;
using Xunit;

namespace SignalForge.Infrastructure.Tests.Sync;

public sealed class SnapshotCheckPlanServiceTests
{
    [Fact]
    public async Task BuildAsync_ReadsPersistedStateBeforePlanningAndSkipsFreshScope()
    {
        var now = new DateTimeOffset(2026, 12, 24, 9, 0, 0, TimeSpan.Zero);
        var scope = new SnapshotCheckScope("source-a", "quarterly-financials", "issuer-1", "all-available-quarters");
        var reader = new FakeSnapshotCheckStateReader([
            new SnapshotCheckState(scope, SnapshotCheckStatus.ValidatedComplete, now.AddHours(-1), now.AddHours(1), null)
        ]);
        var service = new SnapshotCheckPlanService(reader, new SnapshotCheckPlanBuilder(new SnapshotCheckPlanner()));

        var plan = await service.BuildAsync([scope], now, CancellationToken.None);

        reader.RequestedScopes.Should().Equal(scope);
        plan.Decisions.Should().ContainSingle().Which.Action.Should().Be(SnapshotCheckAction.SkipFresh);
    }

    [Fact]
    public async Task BuildAsync_PropagatesStateReadFailureInsteadOfPlanningAsNeverChecked()
    {
        var service = new SnapshotCheckPlanService(
            new ThrowingSnapshotCheckStateReader(),
            new SnapshotCheckPlanBuilder(new SnapshotCheckPlanner()));
        var scope = new SnapshotCheckScope("source-a", "prices", "issuer-1", "2026-12-23");

        var action = () => service.BuildAsync([scope], DateTimeOffset.UtcNow, CancellationToken.None);

        await action.Should().ThrowAsync<InvalidOperationException>().WithMessage("coverage storage unavailable");
    }

    private sealed class FakeSnapshotCheckStateReader(IReadOnlyList<SnapshotCheckState> States) : ISnapshotCheckStateReader
    {
        public IReadOnlyList<SnapshotCheckScope> RequestedScopes { get; private set; } = [];

        public Task<IReadOnlyList<SnapshotCheckState>> ReadAsync(
            IReadOnlyCollection<SnapshotCheckScope> scopes,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            RequestedScopes = scopes.ToArray();
            return Task.FromResult(States);
        }
    }

    private sealed class ThrowingSnapshotCheckStateReader : ISnapshotCheckStateReader
    {
        public Task<IReadOnlyList<SnapshotCheckState>> ReadAsync(
            IReadOnlyCollection<SnapshotCheckScope> scopes,
            CancellationToken cancellationToken) =>
            Task.FromException<IReadOnlyList<SnapshotCheckState>>(new InvalidOperationException("coverage storage unavailable"));
    }
}
