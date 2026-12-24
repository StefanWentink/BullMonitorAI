namespace SignalForge.Application.Sync;

public sealed class SnapshotCheckPlanService(
    ISnapshotCheckStateReader StateReader,
    SnapshotCheckPlanBuilder PlanBuilder)
{
    public async Task<SnapshotCheckPlan> BuildAsync(
        IEnumerable<SnapshotCheckScope> requestedScopes,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(requestedScopes);

        var scopes = requestedScopes.ToArray();
        var states = await StateReader.ReadAsync(scopes, cancellationToken);
        return PlanBuilder.Build(scopes, states, now);
    }
}
