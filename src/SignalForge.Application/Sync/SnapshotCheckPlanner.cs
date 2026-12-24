namespace SignalForge.Application.Sync;

public interface ISnapshotCheckPlanner
{
    SnapshotCheckDecision Decide(SnapshotCheckScope scope, SnapshotCheckState? state, DateTimeOffset now);
}

/// <summary>
/// Evaluates one exact snapshot scope using caller-supplied, locally verified state and policy times.
/// This decision is not a claim and must be re-evaluated before any fetch.
/// </summary>
public sealed class SnapshotCheckPlanner : ISnapshotCheckPlanner
{
    public SnapshotCheckDecision Decide(SnapshotCheckScope scope, SnapshotCheckState? state, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(scope);
        if (state is null)
        {
            return new(scope, SnapshotCheckAction.Fetch, SnapshotCheckReason.NeverChecked, null);
        }

        ValidateState(scope, state, now);
        if (state.ClaimExpiresAt > now)
        {
            return new(scope, SnapshotCheckAction.Wait, SnapshotCheckReason.Pending, state.ClaimExpiresAt);
        }

        if (state.Status == SnapshotCheckStatus.Pending && state.ClaimExpiresAt <= now && state.LastSuccessfulCheckAt is null)
        {
            return new(scope, SnapshotCheckAction.Fetch, SnapshotCheckReason.NeverChecked, null);
        }

        return state.Status switch
        {
            SnapshotCheckStatus.ValidatedComplete or SnapshotCheckStatus.ValidatedEmpty => DecideFreshness(scope, state.NextDueAt!.Value, now),
            SnapshotCheckStatus.Partial or SnapshotCheckStatus.Failed => DecideRetry(scope, state.RetryNotBefore, now),
            SnapshotCheckStatus.Pending => new(scope, SnapshotCheckAction.Wait, SnapshotCheckReason.Pending, null),
            SnapshotCheckStatus.Unavailable => new(scope, SnapshotCheckAction.Blocked, SnapshotCheckReason.Unavailable, null),
            SnapshotCheckStatus.NotApplicable => new(scope, SnapshotCheckAction.Blocked, SnapshotCheckReason.NotApplicable, null),
            _ => throw new ArgumentOutOfRangeException(nameof(state), "Unknown snapshot status.")
        };
    }

    private static SnapshotCheckDecision DecideFreshness(SnapshotCheckScope scope, DateTimeOffset due, DateTimeOffset now) =>
        now < due
            ? new(scope, SnapshotCheckAction.SkipFresh, SnapshotCheckReason.Fresh, due)
            : new(scope, SnapshotCheckAction.Fetch, SnapshotCheckReason.Due, due);

    private static SnapshotCheckDecision DecideRetry(SnapshotCheckScope scope, DateTimeOffset? retry, DateTimeOffset now) =>
        retry switch
        {
            null => new(scope, SnapshotCheckAction.Blocked, SnapshotCheckReason.RetryPolicyUnknown, null),
            var eligible when now < eligible.Value => new(scope, SnapshotCheckAction.Wait, SnapshotCheckReason.RetryWaiting, eligible),
            _ => new(scope, SnapshotCheckAction.Fetch, SnapshotCheckReason.RetryDue, retry)
        };

    private static void ValidateState(SnapshotCheckScope scope, SnapshotCheckState state, DateTimeOffset now)
    {
        if (state.Scope != scope)
        {
            throw new ArgumentException("Snapshot state does not match the requested scope.", nameof(state));
        }

        if (!Enum.IsDefined(state.Status))
        {
            throw new ArgumentOutOfRangeException(nameof(state), "Unknown snapshot status.");
        }

        if (state.LastSuccessfulCheckAt.HasValue != state.NextDueAt.HasValue ||
            state.LastSuccessfulCheckAt > now || state.NextDueAt <= state.LastSuccessfulCheckAt)
        {
            throw new ArgumentException("Successful check and next due times must be paired and ordered; successful checks cannot be in the future.", nameof(state));
        }

        if (state.Status is SnapshotCheckStatus.ValidatedComplete or SnapshotCheckStatus.ValidatedEmpty && state.LastSuccessfulCheckAt is null)
        {
            throw new ArgumentException("Validated coverage requires a successful check and next due time.", nameof(state));
        }

        if (state.RetryNotBefore is not null && state.Status is not (SnapshotCheckStatus.Partial or SnapshotCheckStatus.Failed))
        {
            throw new ArgumentException("A retry time is only valid for a partial or failed attempt.", nameof(state));
        }
    }
}
