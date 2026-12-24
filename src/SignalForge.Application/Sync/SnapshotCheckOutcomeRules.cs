namespace SignalForge.Application.Sync;

public static class SnapshotCheckOutcomeRules
{
    public static void Validate(SnapshotCheckOutcome outcome)
    {
        ArgumentNullException.ThrowIfNull(outcome);
        ValidateTerminalStatus(outcome);
        ValidateCounts(outcome);
        ValidateErrorCode(outcome);

        if (outcome.Status is SnapshotCheckStatus.ValidatedComplete or SnapshotCheckStatus.ValidatedEmpty)
        {
            ValidateSuccessOutcome(outcome);
            return;
        }

        ValidateNonSuccessOutcome(outcome);
    }

    private static void ValidateTerminalStatus(SnapshotCheckOutcome outcome)
    {
        if (!Enum.IsDefined(outcome.Status) || outcome.Status == SnapshotCheckStatus.Pending)
        {
            throw new ArgumentOutOfRangeException(nameof(outcome), "A persisted outcome must have a recognized terminal status.");
        }
    }

    private static void ValidateCounts(SnapshotCheckOutcome outcome)
    {
        if (outcome.ExpectedItemCount < 0 || outcome.ValidatedItemCount < 0 ||
            outcome.ExpectedItemCount.HasValue && outcome.ValidatedItemCount > outcome.ExpectedItemCount)
        {
            throw new ArgumentOutOfRangeException(nameof(outcome), "Outcome item counts must be non-negative and validated count cannot exceed expected count.");
        }
    }

    private static void ValidateErrorCode(SnapshotCheckOutcome outcome)
    {
        if (outcome.ErrorCode is { } errorCode &&
            (string.IsNullOrWhiteSpace(errorCode) || errorCode.Length > 100))
        {
            throw new ArgumentException("Error code must be non-empty and no longer than 100 characters.", nameof(outcome));
        }
    }

    private static void ValidateSuccessOutcome(SnapshotCheckOutcome outcome)
    {
        if (outcome.NextDueAt is null || outcome.NextDueAt <= outcome.CompletedAt || outcome.RetryNotBefore is not null || outcome.ErrorCode is not null)
        {
            throw new ArgumentException("Validated outcomes require a later next-due time and cannot include retry or error metadata.", nameof(outcome));
        }

        if (outcome.Status == SnapshotCheckStatus.ValidatedEmpty && outcome.ValidatedItemCount != 0)
        {
            throw new ArgumentException("A validated-empty outcome must explicitly report zero validated items.", nameof(outcome));
        }
    }

    private static void ValidateNonSuccessOutcome(SnapshotCheckOutcome outcome)
    {
        if (outcome.NextDueAt is not null || outcome.RetryNotBefore < outcome.CompletedAt)
        {
            throw new ArgumentException("Non-success outcomes cannot set next-due time, and retry time cannot precede completion.", nameof(outcome));
        }

        if (outcome.Status is SnapshotCheckStatus.Failed or SnapshotCheckStatus.Partial && outcome.ErrorCode is null)
        {
            throw new ArgumentException("Failed and partial outcomes require an error code.", nameof(outcome));
        }

        if (outcome.Status is SnapshotCheckStatus.Unavailable or SnapshotCheckStatus.NotApplicable &&
            (outcome.RetryNotBefore is not null || outcome.ExpectedItemCount is not null || outcome.ValidatedItemCount is not null))
        {
            throw new ArgumentException("Unavailable and not-applicable outcomes cannot carry retry or item-count values.", nameof(outcome));
        }
    }
}
