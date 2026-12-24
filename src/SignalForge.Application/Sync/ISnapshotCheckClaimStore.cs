namespace SignalForge.Application.Sync;

public interface ISnapshotCheckClaimStore
{
    Task<SnapshotCheckDecision> TryClaimAsync(
        SnapshotCheckScope scope,
        Guid claimToken,
        DateTimeOffset now,
        DateTimeOffset leaseExpiresAt,
        CancellationToken cancellationToken);
}
