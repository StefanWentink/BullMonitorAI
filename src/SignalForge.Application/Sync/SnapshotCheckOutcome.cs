namespace SignalForge.Application.Sync;

public sealed record SnapshotCheckOutcome(
    SnapshotCheckStatus Status,
    DateTimeOffset CompletedAt,
    DateTimeOffset? NextDueAt = null,
    DateTimeOffset? RetryNotBefore = null,
    long? ExpectedItemCount = null,
    long? ValidatedItemCount = null,
    string? ErrorCode = null);

public interface ISnapshotCheckOutcomeStore
{
    Task PersistAsync(
        SnapshotCheckScope scope,
        Guid claimToken,
        SnapshotCheckOutcome outcome,
        DateTimeOffset now,
        CancellationToken cancellationToken);
}
