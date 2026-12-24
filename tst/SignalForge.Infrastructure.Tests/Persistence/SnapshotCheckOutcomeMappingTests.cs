using FluentAssertions;
using SignalForge.Application.Sync;
using SignalForge.Infrastructure.Persistence;
using Xunit;

namespace SignalForge.Infrastructure.Tests.Persistence;

public sealed class SnapshotCheckOutcomeMappingTests
{
    private static readonly DateTimeOffset AttemptedAt = new(2026, 12, 24, 8, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Now = AttemptedAt.AddMinutes(2);
    private static readonly SnapshotCheckScope Scope = new("source-a", "quarterly-financials", "issuer-1", "all-available-quarters");
    private static readonly Guid ClaimToken = Guid.Parse("aaaa0000-0000-0000-0000-000000000001");

    [Fact]
    public void ApplyOutcome_ValidatedSuccess_UpdatesFreshnessAndClearsClaim()
    {
        var record = ClaimedRecord();
        var outcome = new SnapshotCheckOutcome(
            SnapshotCheckStatus.ValidatedComplete,
            Now,
            Now.AddDays(1),
            ExpectedItemCount: 12,
            ValidatedItemCount: 12);

        SnapshotCheckOutcomeStore.ApplyOutcome(record, Scope, ClaimToken, outcome, Now);

        record.Status.Should().Be(SnapshotCheckStatus.ValidatedComplete);
        record.LastSuccessfulCheckAt.Should().Be(Now);
        record.NextDueAt.Should().Be(Now.AddDays(1));
        record.ExpectedItemCount.Should().Be(12);
        record.ValidatedItemCount.Should().Be(12);
        record.ClaimToken.Should().BeNull();
        record.ClaimExpiresAt.Should().BeNull();
    }

    [Fact]
    public void ApplyOutcome_FailurePreservesEarlierSuccessWithoutMarkingFresh()
    {
        var previousSuccess = AttemptedAt.AddDays(-2);
        var previousDue = AttemptedAt.AddDays(-1);
        var record = ClaimedRecord(previousSuccess, previousDue);
        var retryAt = Now.AddMinutes(5);
        var outcome = new SnapshotCheckOutcome(
            SnapshotCheckStatus.Failed,
            Now,
            RetryNotBefore: retryAt,
            ErrorCode: "SourceUnavailable");

        SnapshotCheckOutcomeStore.ApplyOutcome(record, Scope, ClaimToken, outcome, Now);

        record.Status.Should().Be(SnapshotCheckStatus.Failed);
        record.LastSuccessfulCheckAt.Should().Be(previousSuccess);
        record.NextDueAt.Should().Be(previousDue);
        record.RetryNotBefore.Should().Be(retryAt);
        record.ErrorCode.Should().Be("SourceUnavailable");
        record.ClaimToken.Should().BeNull();
        record.ClaimExpiresAt.Should().BeNull();
    }

    [Fact]
    public void ApplyOutcome_WrongToken_RejectsWithoutMutatingRecord()
    {
        var record = ClaimedRecord();
        var originalStatus = record.Status;
        var outcome = new SnapshotCheckOutcome(SnapshotCheckStatus.Failed, Now, ErrorCode: "SourceUnavailable");

        var action = () => SnapshotCheckOutcomeStore.ApplyOutcome(record, Scope, Guid.NewGuid(), outcome, Now);

        action.Should().Throw<InvalidOperationException>().WithMessage("*owned by another caller*");
        record.Status.Should().Be(originalStatus);
        record.ClaimToken.Should().Be(ClaimToken);
    }

    [Fact]
    public void ApplyOutcome_ExpiredLease_RejectsStaleWorker()
    {
        var record = ClaimedRecord(claimExpiresAt: Now);
        var outcome = new SnapshotCheckOutcome(SnapshotCheckStatus.Failed, Now, ErrorCode: "SourceUnavailable");

        var action = () => SnapshotCheckOutcomeStore.ApplyOutcome(record, Scope, ClaimToken, outcome, Now);

        action.Should().Throw<InvalidOperationException>().WithMessage("*expired*");
        record.ClaimToken.Should().Be(ClaimToken);
    }

    [Fact]
    public void ApplyOutcome_CompletionBeforeAttempt_RejectsInvalidTimeOrder()
    {
        var record = ClaimedRecord();
        var outcome = new SnapshotCheckOutcome(SnapshotCheckStatus.Failed, AttemptedAt.AddTicks(-1), ErrorCode: "SourceUnavailable");

        var action = () => SnapshotCheckOutcomeStore.ApplyOutcome(record, Scope, ClaimToken, outcome, Now);

        action.Should().Throw<ArgumentException>().WithMessage("*cannot precede the claimed attempt*");
    }

    private static SnapshotCoverageRecord ClaimedRecord(
        DateTimeOffset? lastSuccessfulCheckAt = null,
        DateTimeOffset? nextDueAt = null,
        DateTimeOffset? claimExpiresAt = null) =>
        new()
        {
            ScopeKeyHash = Scope.GetStableKeyHash(),
            Source = Scope.Source,
            Dataset = Scope.Dataset,
            Entity = Scope.Entity,
            Scope = Scope.Scope,
            Status = lastSuccessfulCheckAt is null ? SnapshotCheckStatus.Pending : SnapshotCheckStatus.ValidatedComplete,
            LastAttemptAt = AttemptedAt,
            LastSuccessfulCheckAt = lastSuccessfulCheckAt,
            NextDueAt = nextDueAt,
            ClaimToken = ClaimToken,
            ClaimExpiresAt = claimExpiresAt ?? Now.AddMinutes(1)
        };
}
