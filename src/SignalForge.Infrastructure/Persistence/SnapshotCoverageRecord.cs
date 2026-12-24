using SignalForge.Application.Sync;

namespace SignalForge.Infrastructure.Persistence;

internal sealed class SnapshotCoverageRecord
{
    public byte[] ScopeKeyHash { get; set; } = [];
    public required string Source { get; set; }
    public required string Dataset { get; set; }
    public required string Entity { get; set; }
    public required string Scope { get; set; }
    public SnapshotCheckStatus Status { get; set; }
    public DateTimeOffset LastAttemptAt { get; set; }
    public DateTimeOffset? LastSuccessfulCheckAt { get; set; }
    public DateTimeOffset? NextDueAt { get; set; }
    public DateTimeOffset? RetryNotBefore { get; set; }
    public long? ExpectedItemCount { get; set; }
    public long? ValidatedItemCount { get; set; }
    public Guid? LastJobId { get; set; }
    public Guid? ClaimToken { get; set; }
    public DateTimeOffset? ClaimExpiresAt { get; set; }
    public string? ErrorCode { get; set; }
    public byte[] Version { get; set; } = [];
}
