namespace SignalForge.Application.Sync;

public sealed record SnapshotCheckClaimResult(
    SnapshotCheckDecision Decision,
    Guid? ClaimToken,
    DateTimeOffset? LeaseExpiresAt);

public sealed class SnapshotCheckClaimService(
    ISnapshotCheckClaimStore ClaimStore,
    TimeProvider TimeProvider)
{
    public async Task<SnapshotCheckClaimResult> TryClaimAsync(
        SnapshotCheckScope scope,
        TimeSpan leaseDuration,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(scope);
        if (leaseDuration <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(leaseDuration), "Claim lease duration must be positive.");
        }

        var now = TimeProvider.GetUtcNow();
        var token = Guid.NewGuid();
        var leaseExpiresAt = now + leaseDuration;
        var decision = await ClaimStore.TryClaimAsync(scope, token, now, leaseExpiresAt, cancellationToken);
        var acquired = decision.Action == SnapshotCheckAction.Fetch;
        return new SnapshotCheckClaimResult(decision, acquired ? token : null, acquired ? leaseExpiresAt : null);
    }
}
