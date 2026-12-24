using FluentAssertions;
using SignalForge.Application.Sync;
using Xunit;

namespace SignalForge.Infrastructure.Tests.Sync;

public sealed class SnapshotCheckPlannerTests
{
    private static readonly DateTimeOffset CheckedAt = new(2026, 12, 24, 8, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset DueAt = CheckedAt.AddHours(12);
    private static readonly SnapshotCheckScope Company = new("source-a", "quarterly-financials", "issuer-1", "all-available-quarters");
    private readonly SnapshotCheckPlanner _planner = new();

    [Fact]
    public void Decide_NoLocalState_RequestsCheck()
    {
        var result = _planner.Decide(Company, null, CheckedAt);

        result.Should().Be(new SnapshotCheckDecision(Company, SnapshotCheckAction.Fetch, SnapshotCheckReason.NeverChecked, null));
    }

    [Theory]
    [InlineData(SnapshotCheckStatus.ValidatedComplete)]
    [InlineData(SnapshotCheckStatus.ValidatedEmpty)]
    public void Decide_ValidatedCheckBeforeDue_SkipsWithoutFetch(SnapshotCheckStatus status)
    {
        var state = State(status);

        var result = _planner.Decide(Company, state, DueAt.AddTicks(-1));

        result.Should().Be(new SnapshotCheckDecision(Company, SnapshotCheckAction.SkipFresh, SnapshotCheckReason.Fresh, DueAt));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Decide_AtOrAfterDue_RequestsNormalRefresh(int secondsAfterDue)
    {
        var result = _planner.Decide(Company, State(SnapshotCheckStatus.ValidatedComplete), DueAt.AddSeconds(secondsAfterDue));

        result.Should().Be(new SnapshotCheckDecision(Company, SnapshotCheckAction.Fetch, SnapshotCheckReason.Due, DueAt));
    }

    [Theory]
    [InlineData(SnapshotCheckStatus.Partial)]
    [InlineData(SnapshotCheckStatus.Failed)]
    public void Decide_IncompleteAttemptAfterEarlierSuccess_DoesNotMarkWorkFresh(SnapshotCheckStatus status)
    {
        var state = State(status, CheckedAt.AddMinutes(1));

        var beforeRetry = _planner.Decide(Company, state, CheckedAt);
        var atRetry = _planner.Decide(Company, state, CheckedAt.AddMinutes(1));

        beforeRetry.Should().Be(new SnapshotCheckDecision(Company, SnapshotCheckAction.Wait, SnapshotCheckReason.RetryWaiting, CheckedAt.AddMinutes(1)));
        atRetry.Should().Be(new SnapshotCheckDecision(Company, SnapshotCheckAction.Fetch, SnapshotCheckReason.RetryDue, CheckedAt.AddMinutes(1)));
    }

    [Theory]
    [InlineData(SnapshotCheckStatus.Partial)]
    [InlineData(SnapshotCheckStatus.Failed)]
    public void Decide_IncompleteAttemptWithoutRetryPolicy_BlocksRatherThanAssumeRetry(SnapshotCheckStatus status)
    {
        var result = _planner.Decide(Company, State(status), CheckedAt);

        result.Should().Be(new SnapshotCheckDecision(Company, SnapshotCheckAction.Blocked, SnapshotCheckReason.RetryPolicyUnknown, null));
    }

    [Theory]
    [InlineData(SnapshotCheckStatus.Partial)]
    [InlineData(SnapshotCheckStatus.Failed)]
    public void Decide_IncompleteFirstAttempt_RetriesWhenPolicyAllows(SnapshotCheckStatus status)
    {
        var state = new SnapshotCheckState(Company, status, null, null, CheckedAt);

        var result = _planner.Decide(Company, state, CheckedAt);

        result.Should().Be(new SnapshotCheckDecision(Company, SnapshotCheckAction.Fetch, SnapshotCheckReason.RetryDue, CheckedAt));
    }

    [Fact]
    public void Decide_ActiveClaim_WaitsUntilLeaseExpires()
    {
        var leaseExpiresAt = CheckedAt.AddMinutes(2);
        var state = new SnapshotCheckState(Company, SnapshotCheckStatus.Pending, null, null, null, leaseExpiresAt);

        var result = _planner.Decide(Company, state, CheckedAt);

        result.Should().Be(new SnapshotCheckDecision(Company, SnapshotCheckAction.Wait, SnapshotCheckReason.Pending, leaseExpiresAt));
    }

    [Fact]
    public void Decide_ExpiredFirstAttemptClaim_BecomesEligibleAgain()
    {
        var state = new SnapshotCheckState(Company, SnapshotCheckStatus.Pending, null, null, null, CheckedAt);

        var result = _planner.Decide(Company, state, CheckedAt);

        result.Should().Be(new SnapshotCheckDecision(Company, SnapshotCheckAction.Fetch, SnapshotCheckReason.NeverChecked, null));
    }

    [Theory]
    [InlineData(SnapshotCheckStatus.Pending, SnapshotCheckAction.Wait, SnapshotCheckReason.Pending)]
    [InlineData(SnapshotCheckStatus.Unavailable, SnapshotCheckAction.Blocked, SnapshotCheckReason.Unavailable)]
    [InlineData(SnapshotCheckStatus.NotApplicable, SnapshotCheckAction.Blocked, SnapshotCheckReason.NotApplicable)]
    public void Decide_OtherCoverageStates_DoNotFetchOrClaimFreshness(SnapshotCheckStatus status, SnapshotCheckAction action, SnapshotCheckReason reason)
    {
        var result = _planner.Decide(Company, State(status), CheckedAt);

        result.Should().Be(new SnapshotCheckDecision(Company, action, reason, null));
    }

    [Fact]
    public void Decide_SuccessAndRepeatForSameScope_OnlyFirstDecisionFetches()
    {
        var decisions = new[]
        {
            _planner.Decide(Company, null, CheckedAt),
            _planner.Decide(Company, State(SnapshotCheckStatus.ValidatedComplete), CheckedAt.AddHours(1))
        };

        decisions.Count(decision => decision.Action == SnapshotCheckAction.Fetch).Should().Be(1);
        decisions[1].Reason.Should().Be(SnapshotCheckReason.Fresh);
    }

    [Theory]
    [InlineData("source-b", "quarterly-financials", "issuer-1", "all-available-quarters")]
    [InlineData("source-a", "annual-financials", "issuer-1", "all-available-quarters")]
    [InlineData("source-a", "quarterly-financials", "issuer-2", "all-available-quarters")]
    [InlineData("source-a", "quarterly-financials", "issuer-1", "other-period")]
    [InlineData("source-A", "quarterly-financials", "issuer-1", "all-available-quarters")]
    public void Decide_StateForDifferentScope_RejectsRatherThanSkip(string source, string dataset, string entity, string scope)
    {
        var requested = new SnapshotCheckScope(source, dataset, entity, scope);
        var action = () => _planner.Decide(requested, State(SnapshotCheckStatus.ValidatedComplete), CheckedAt);

        action.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Decide_DifferentOffsetForSameInstant_UsesAbsoluteTime()
    {
        var result = _planner.Decide(Company, State(SnapshotCheckStatus.ValidatedComplete), DueAt.ToOffset(TimeSpan.FromHours(-5)));

        result.Action.Should().Be(SnapshotCheckAction.Fetch);
        result.Reason.Should().Be(SnapshotCheckReason.Due);
    }

    [Theory]
    [InlineData(SnapshotCheckStatus.ValidatedComplete)]
    [InlineData(SnapshotCheckStatus.ValidatedEmpty)]
    public void Decide_ValidatedWithoutSuccessfulTiming_RejectsState(SnapshotCheckStatus status)
    {
        var state = new SnapshotCheckState(Company, status, null, null, null);
        var action = () => _planner.Decide(Company, state, CheckedAt);

        action.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Decide_LastSuccessfulCheckInFuture_RejectsState()
    {
        var action = () => _planner.Decide(Company, State(SnapshotCheckStatus.ValidatedComplete), CheckedAt.AddTicks(-1));

        action.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Decide_DueTimeNotAfterSuccess_RejectsState()
    {
        var state = new SnapshotCheckState(Company, SnapshotCheckStatus.ValidatedComplete, CheckedAt, CheckedAt, null);
        var action = () => _planner.Decide(Company, state, CheckedAt);

        action.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Decide_UnpairedSuccessfulTiming_RejectsState(bool missingSuccess)
    {
        var state = new SnapshotCheckState(Company, SnapshotCheckStatus.Partial, missingSuccess ? null : CheckedAt, missingSuccess ? DueAt : null, null);
        var action = () => _planner.Decide(Company, state, CheckedAt);

        action.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Decide_RetryTimeForCompletedCoverage_RejectsState()
    {
        var action = () => _planner.Decide(Company, State(SnapshotCheckStatus.ValidatedComplete, DueAt), CheckedAt);

        action.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Decide_UnknownStatus_RejectsState()
    {
        var action = () => _planner.Decide(Company, State((SnapshotCheckStatus)999), CheckedAt);

        action.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Theory]
    [InlineData("", "dataset", "entity", "scope")]
    [InlineData("source", " ", "entity", "scope")]
    [InlineData("source", "dataset", "", "scope")]
    [InlineData("source", "dataset", "entity", " ")]
    public void Scope_MissingComponent_RejectsInput(string source, string dataset, string entity, string scope)
    {
        var action = () => new SnapshotCheckScope(source, dataset, entity, scope);

        action.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Scope_NullComponent_RejectsInput()
    {
        var action = () => new SnapshotCheckScope(null!, "dataset", "entity", "scope");

        action.Should().Throw<ArgumentNullException>();
    }

    private static SnapshotCheckState State(SnapshotCheckStatus status, DateTimeOffset? retry = null) =>
        new(Company, status, CheckedAt, DueAt, retry);
}
