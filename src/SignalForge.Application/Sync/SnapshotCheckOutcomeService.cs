namespace SignalForge.Application.Sync;

public sealed class SnapshotCheckOutcomeService(
    ISnapshotCheckOutcomeStore OutcomeStore,
    TimeProvider TimeProvider)
{
    public async Task PersistAsync(
        SnapshotCheckScope scope,
        Guid claimToken,
        SnapshotCheckOutcome outcome,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(outcome);
        if (claimToken == Guid.Empty)
        {
            throw new ArgumentException("A non-empty claim token is required.", nameof(claimToken));
        }

        SnapshotCheckOutcomeRules.Validate(outcome);
        var now = TimeProvider.GetUtcNow();
        if (outcome.CompletedAt > now)
        {
            throw new ArgumentException("Outcome completion time cannot be in the future.", nameof(outcome));
        }

        await OutcomeStore.PersistAsync(scope, claimToken, outcome, now, cancellationToken);
    }
}
