using FluentAssertions;
using SignalForge.Application.Sync;
using Xunit;

namespace SignalForge.Infrastructure.Tests.Sync;

public sealed class SnapshotCheckPlanRequestServiceTests
{
    [Fact]
    public async Task BuildAsync_ValidRequestUsesCurrentStateAndInjectedClock()
    {
        var now = new DateTimeOffset(2026, 12, 24, 9, 0, 0, TimeSpan.Zero);
        var requested = new SnapshotCheckPlanScopeRequest("source-a", "quarterly-financials", "issuer-1", "latest");
        var scope = new SnapshotCheckScope("source-a", "quarterly-financials", "issuer-1", "latest");
        var reader = new RecordingStateReader([
            new SnapshotCheckState(scope, SnapshotCheckStatus.ValidatedComplete, now.AddHours(-1), now.AddHours(1), null)
        ]);
        var service = CreateService(reader, now);

        var result = await service.BuildAsync(new SnapshotCheckPlanRequest([requested]), CancellationToken.None);

        result.Errors.Should().BeEmpty();
        var plan = result.Plan ?? throw new InvalidOperationException("A valid request must produce a plan.");
        plan.Decisions.Should().ContainSingle().Which.Action.Should().Be(SnapshotCheckAction.SkipFresh);
        reader.RequestedScopes.Should().ContainSingle().Which.Should().Be(scope);
    }

    [Fact]
    public async Task BuildAsync_InvalidRequestsReturnValidationErrorsWithoutReadingState()
    {
        var validScope = new SnapshotCheckPlanScopeRequest("source-a", "prices", "issuer-1", "2026-12-24");
        SnapshotCheckPlanRequest[] invalidRequests =
        [
            new(null),
            new([]),
            new([null]),
            new([validScope with { Source = " " }]),
            new([validScope with { Entity = new string('x', SnapshotCheckScope.EntityMaximumLength + 1) }]),
            new([validScope, validScope]),
            new(Enumerable.Repeat<SnapshotCheckPlanScopeRequest?>(validScope, SnapshotCheckPlanRequestService.MaximumScopesPerRequest + 1).ToArray())
        ];

        foreach (var request in invalidRequests)
        {
            var reader = new RecordingStateReader([]);
            var service = CreateService(reader, DateTimeOffset.UtcNow);

            var result = await service.BuildAsync(request, CancellationToken.None);

            result.Plan.Should().BeNull();
            result.Errors.Should().NotBeEmpty();
            reader.CallCount.Should().Be(0);
        }
    }

    private static SnapshotCheckPlanRequestService CreateService(RecordingStateReader reader, DateTimeOffset now) =>
        new(new SnapshotCheckPlanService(reader, new SnapshotCheckPlanBuilder(new SnapshotCheckPlanner())), new FixedTimeProvider(now));

    private sealed class FixedTimeProvider(DateTimeOffset UtcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => UtcNow;
    }

    private sealed class RecordingStateReader(IReadOnlyList<SnapshotCheckState> States) : ISnapshotCheckStateReader
    {
        public IReadOnlyList<SnapshotCheckScope> RequestedScopes { get; private set; } = [];
        public int CallCount { get; private set; }

        public Task<IReadOnlyList<SnapshotCheckState>> ReadAsync(
            IReadOnlyCollection<SnapshotCheckScope> scopes,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            CallCount++;
            RequestedScopes = scopes.ToArray();
            return Task.FromResult(States);
        }
    }
}
