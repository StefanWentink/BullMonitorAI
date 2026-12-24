namespace SignalForge.Application.Sync;

/// <summary>Identifies the exact source-supported scope checked; values are compared exactly.</summary>
public sealed record SnapshotCheckScope
{
    public SnapshotCheckScope(string source, string dataset, string entity, string scope)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        ArgumentException.ThrowIfNullOrWhiteSpace(dataset);
        ArgumentException.ThrowIfNullOrWhiteSpace(entity);
        ArgumentException.ThrowIfNullOrWhiteSpace(scope);

        Source = source;
        Dataset = dataset;
        Entity = entity;
        Scope = scope;
    }

    public string Source { get; }
    public string Dataset { get; }
    public string Entity { get; }
    public string Scope { get; }
}

public enum SnapshotCheckStatus
{
    Pending,
    ValidatedComplete,
    ValidatedEmpty,
    Partial,
    Failed,
    Unavailable,
    NotApplicable
}

/// <summary>
/// Represents the latest attempt and, separately, any earlier validated check for the same scope.
/// Validated statuses require source-specific evidence and a durable commit by the caller.
/// </summary>
public sealed record SnapshotCheckState(
    SnapshotCheckScope Scope,
    SnapshotCheckStatus Status,
    DateTimeOffset? LastSuccessfulCheckAt,
    DateTimeOffset? NextDueAt,
    DateTimeOffset? RetryNotBefore);

public enum SnapshotCheckAction
{
    Fetch,
    SkipFresh,
    Wait,
    Blocked
}

public enum SnapshotCheckReason
{
    NeverChecked,
    Due,
    Fresh,
    Pending,
    RetryDue,
    RetryWaiting,
    RetryPolicyUnknown,
    Unavailable,
    NotApplicable
}

public sealed record SnapshotCheckDecision(
    SnapshotCheckScope Scope,
    SnapshotCheckAction Action,
    SnapshotCheckReason Reason,
    DateTimeOffset? NextEligibleAt);
