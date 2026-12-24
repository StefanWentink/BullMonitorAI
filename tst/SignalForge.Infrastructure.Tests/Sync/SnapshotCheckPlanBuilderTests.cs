using FluentAssertions;
using SignalForge.Application.Sync;
using Xunit;

namespace SignalForge.Infrastructure.Tests.Sync;

public sealed class SnapshotCheckPlanBuilderTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 9, 0, 0, TimeSpan.Zero);
    private static readonly SnapshotCheckScope FreshScope = new("source-a", "quarterly-financials", "issuer-1", "all-available-quarters");
    private static readonly SnapshotCheckScope DueScope = new("source-a", "quarterly-financials", "issuer-2", "all-available-quarters");
    private static readonly SnapshotCheckScope FailedScope = new("source-a", "quarterly-financials", "issuer-3", "all-available-quarters");
    private static readonly SnapshotCheckScope NewScope = new("source-a", "quarterly-financials", "issuer-4", "all-available-quarters");
    private readonly SnapshotCheckPlanBuilder _builder = new(new SnapshotCheckPlanner());

    [Fact]
    public void Build_MixedLocalCoverage_ReturnsOneDecisionPerRequestedScope()
    {
        var scopes = new[] { FreshScope, DueScope, FailedScope, NewScope };
        var states = new[]
        {
            State(FreshScope, SnapshotCheckStatus.ValidatedComplete, Now.AddHours(1)),
            State(DueScope, SnapshotCheckStatus.ValidatedEmpty, Now),
            State(FailedScope, SnapshotCheckStatus.Failed, Now.AddMinutes(5))
        };

        var plan = _builder.Build(scopes, states, Now);

        plan.Decisions.Select(decision => decision.Scope).Should().Equal(scopes);
        plan.Decisions.Select(decision => decision.Action).Should().Equal(
            SnapshotCheckAction.SkipFresh,
            SnapshotCheckAction.Fetch,
            SnapshotCheckAction.Wait,
            SnapshotCheckAction.Fetch);
        plan.FetchCount.Should().Be(2);
        plan.SkipCount.Should().Be(1);
        plan.WaitCount.Should().Be(1);
        plan.BlockedCount.Should().Be(0);
    }

    [Fact]
    public void Build_EmptyRequests_ReturnsEmptyPlan()
    {
        var plan = _builder.Build([], [], Now);

        plan.Decisions.Should().BeEmpty();
        plan.FetchCount.Should().Be(0);
    }

    [Fact]
    public void Build_DuplicateRequestedScope_RejectsPlan()
    {
        var action = () => _builder.Build([FreshScope, FreshScope], [], Now);

        action.Should().Throw<ArgumentException>().WithMessage("*only appear once*");
    }

    [Fact]
    public void Build_DuplicateLocalState_RejectsPlanRatherThanChooseOne()
    {
        var state = State(FreshScope, SnapshotCheckStatus.ValidatedComplete, Now.AddHours(1));
        var action = () => _builder.Build([FreshScope], [state, state], Now);

        action.Should().Throw<ArgumentException>().WithMessage("*duplicate entries*");
    }

    [Fact]
    public void Build_StateForUnrequestedScope_RejectsPlan()
    {
        var action = () => _builder.Build([FreshScope], [State(DueScope, SnapshotCheckStatus.ValidatedComplete, Now.AddHours(1))], Now);

        action.Should().Throw<ArgumentException>().WithMessage("*was not requested*");
    }

    [Fact]
    public void Build_NullRequestedScope_RejectsPlan()
    {
        var action = () => _builder.Build([null!], [], Now);

        action.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Build_NullLocalState_RejectsPlan()
    {
        var action = () => _builder.Build([FreshScope], [null!], Now);

        action.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Build_NullCollections_RejectsInputs()
    {
        var nullRequests = () => _builder.Build(null!, [], Now);
        var nullStates = () => _builder.Build([FreshScope], null!, Now);

        nullRequests.Should().Throw<ArgumentNullException>();
        nullStates.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Build_ReturnedDecisionsCannotBeMutatedThroughCollectionCast()
    {
        var plan = _builder.Build([NewScope], [], Now);
        var decisions = plan.Decisions;
        var action = () => ((IList<SnapshotCheckDecision>)decisions).Add(
            new SnapshotCheckDecision(FreshScope, SnapshotCheckAction.Fetch, SnapshotCheckReason.Due, null));

        action.Should().Throw<NotSupportedException>();
        plan.Decisions.Should().ContainSingle();
    }

    private static SnapshotCheckState State(SnapshotCheckScope scope, SnapshotCheckStatus status, DateTimeOffset due) =>
        new(scope, status, Now.AddHours(-1), due, status is SnapshotCheckStatus.Partial or SnapshotCheckStatus.Failed ? due : null);
}
