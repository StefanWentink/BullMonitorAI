namespace SignalForge.Application.Sync;

public sealed record SnapshotCheckPlan(IReadOnlyList<SnapshotCheckDecision> Decisions)
{
    public int FetchCount => Decisions.Count(decision => decision.Action == SnapshotCheckAction.Fetch);
    public int SkipCount => Decisions.Count(decision => decision.Action == SnapshotCheckAction.SkipFresh);
    public int WaitCount => Decisions.Count(decision => decision.Action == SnapshotCheckAction.Wait);
    public int BlockedCount => Decisions.Count(decision => decision.Action == SnapshotCheckAction.Blocked);
}

/// <summary>Builds a side-effect-free plan from requested scopes and already-loaded local state.</summary>
public sealed class SnapshotCheckPlanBuilder(ISnapshotCheckPlanner Planner)
{
    public SnapshotCheckPlan Build(
        IEnumerable<SnapshotCheckScope> requestedScopes,
        IEnumerable<SnapshotCheckState> localStates,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(Planner);
        ArgumentNullException.ThrowIfNull(requestedScopes);
        ArgumentNullException.ThrowIfNull(localStates);

        var scopes = requestedScopes.ToArray();
        var states = localStates.ToArray();
        var requested = BuildRequestedSet(scopes);
        var stateByScope = BuildStateMap(states, requested);
        var decisions = scopes
            .Select(scope => Planner.Decide(scope, stateByScope.GetValueOrDefault(scope), now))
            .ToArray();

        return new SnapshotCheckPlan(Array.AsReadOnly(decisions));
    }

    private static HashSet<SnapshotCheckScope> BuildRequestedSet(IReadOnlyList<SnapshotCheckScope> scopes)
    {
        var requested = new HashSet<SnapshotCheckScope>();
        foreach (var scope in scopes)
        {
            ArgumentNullException.ThrowIfNull(scope);
            if (!requested.Add(scope))
            {
                throw new ArgumentException("A snapshot scope can only appear once in a plan.", nameof(scopes));
            }
        }

        return requested;
    }

    private static Dictionary<SnapshotCheckScope, SnapshotCheckState> BuildStateMap(
        IReadOnlyList<SnapshotCheckState> states,
        HashSet<SnapshotCheckScope> requested)
    {
        var stateByScope = new Dictionary<SnapshotCheckScope, SnapshotCheckState>();
        foreach (var state in states)
        {
            ArgumentNullException.ThrowIfNull(state);
            ArgumentNullException.ThrowIfNull(state.Scope);
            if (!requested.Contains(state.Scope))
            {
                throw new ArgumentException("Local state contains a scope that was not requested.", nameof(states));
            }

            if (!stateByScope.TryAdd(state.Scope, state))
            {
                throw new ArgumentException("Local state contains duplicate entries for a requested scope.", nameof(states));
            }
        }

        return stateByScope;
    }
}
