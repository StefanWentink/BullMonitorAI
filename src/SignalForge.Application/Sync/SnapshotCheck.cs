using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace SignalForge.Application.Sync;

/// <summary>Identifies the exact source-supported scope checked; values are compared exactly.</summary>
public sealed record SnapshotCheckScope
{
    public const int SourceMaximumLength = 100;
    public const int DatasetMaximumLength = 100;
    public const int EntityMaximumLength = 200;
    public const int ScopeMaximumLength = 400;

    public SnapshotCheckScope(string source, string dataset, string entity, string scope)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        ArgumentException.ThrowIfNullOrWhiteSpace(dataset);
        ArgumentException.ThrowIfNullOrWhiteSpace(entity);
        ArgumentException.ThrowIfNullOrWhiteSpace(scope);
        ValidateLength(source, SourceMaximumLength, nameof(source));
        ValidateLength(dataset, DatasetMaximumLength, nameof(dataset));
        ValidateLength(entity, EntityMaximumLength, nameof(entity));
        ValidateLength(scope, ScopeMaximumLength, nameof(scope));

        Source = source;
        Dataset = dataset;
        Entity = entity;
        Scope = scope;
    }

    public string Source { get; }
    public string Dataset { get; }
    public string Entity { get; }
    public string Scope { get; }

    public byte[] GetStableKeyHash()
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        AppendComponent(hash, Source);
        AppendComponent(hash, Dataset);
        AppendComponent(hash, Entity);
        AppendComponent(hash, Scope);
        return hash.GetHashAndReset();
    }

    private static void ValidateLength(string value, int maximumLength, string parameterName)
    {
        if (value.Length > maximumLength)
        {
            throw new ArgumentOutOfRangeException(parameterName, $"The value cannot exceed {maximumLength} characters.");
        }
    }

    private static void AppendComponent(IncrementalHash hash, string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
        Span<byte> length = stackalloc byte[sizeof(int)];
        BinaryPrimitives.WriteInt32BigEndian(length, bytes.Length);
        hash.AppendData(length);
        hash.AppendData(bytes);
    }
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
    DateTimeOffset? RetryNotBefore,
    DateTimeOffset? ClaimExpiresAt = null);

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
