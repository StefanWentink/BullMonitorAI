namespace SignalForge.Application.Sync;

public sealed record SnapshotCheckPlanScopeRequest(
    string? Source,
    string? Dataset,
    string? Entity,
    string? Scope);

public sealed record SnapshotCheckPlanRequest(IReadOnlyList<SnapshotCheckPlanScopeRequest?>? Scopes);

public sealed record SnapshotCheckPlanRequestResult(
    SnapshotCheckPlan? Plan,
    IReadOnlyDictionary<string, string[]> Errors);
