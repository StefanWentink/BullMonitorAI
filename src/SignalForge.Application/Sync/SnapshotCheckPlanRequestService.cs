namespace SignalForge.Application.Sync;

public sealed class SnapshotCheckPlanRequestService(
    SnapshotCheckPlanService PlanService,
    TimeProvider TimeProvider)
{
    public const int MaximumScopesPerRequest = 128;

    public async Task<SnapshotCheckPlanRequestResult> BuildAsync(
        SnapshotCheckPlanRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var errors = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        if (request.Scopes is null or { Count: 0 })
        {
            AddError(errors, nameof(request.Scopes), "At least one snapshot scope is required.");
            return Invalid(errors);
        }

        if (request.Scopes.Count > MaximumScopesPerRequest)
        {
            AddError(errors, nameof(request.Scopes), $"A plan can contain no more than {MaximumScopesPerRequest} scopes.");
            return Invalid(errors);
        }

        var scopes = new List<SnapshotCheckScope>(request.Scopes.Count);
        var distinctScopes = new HashSet<SnapshotCheckScope>();
        for (var index = 0; index < request.Scopes.Count; index++)
        {
            var item = request.Scopes[index];
            if (item is null)
            {
                AddError(errors, $"Scopes[{index}]", "Snapshot scope cannot be null.");
                continue;
            }

            var prefix = $"Scopes[{index}]";
            var valid = true;
            valid &= TryGetComponent(errors, $"{prefix}.{nameof(item.Source)}", item.Source, SnapshotCheckScope.SourceMaximumLength, out var source);
            valid &= TryGetComponent(errors, $"{prefix}.{nameof(item.Dataset)}", item.Dataset, SnapshotCheckScope.DatasetMaximumLength, out var dataset);
            valid &= TryGetComponent(errors, $"{prefix}.{nameof(item.Entity)}", item.Entity, SnapshotCheckScope.EntityMaximumLength, out var entity);
            valid &= TryGetComponent(errors, $"{prefix}.{nameof(item.Scope)}", item.Scope, SnapshotCheckScope.ScopeMaximumLength, out var requestedScope);
            if (!valid)
            {
                continue;
            }

            var scope = new SnapshotCheckScope(source, dataset, entity, requestedScope);
            if (!distinctScopes.Add(scope))
            {
                AddError(errors, prefix, "A snapshot scope can only appear once in a plan.");
                continue;
            }

            scopes.Add(scope);
        }

        if (errors.Count > 0)
        {
            return Invalid(errors);
        }

        var plan = await PlanService.BuildAsync(scopes, TimeProvider.GetUtcNow(), cancellationToken);
        return new SnapshotCheckPlanRequestResult(plan, new Dictionary<string, string[]>());
    }

    private static bool TryGetComponent(
        IDictionary<string, List<string>> errors,
        string key,
        string? value,
        int maximumLength,
        out string validatedValue)
    {
        validatedValue = string.Empty;
        if (string.IsNullOrWhiteSpace(value))
        {
            AddError(errors, key, "Value is required.");
            return false;
        }

        if (value.Length > maximumLength)
        {
            AddError(errors, key, $"Value cannot exceed {maximumLength} characters.");
            return false;
        }

        validatedValue = value;
        return true;
    }

    private static void AddError(IDictionary<string, List<string>> errors, string key, string message)
    {
        if (!errors.TryGetValue(key, out var messages))
        {
            messages = [];
            errors.Add(key, messages);
        }

        messages.Add(message);
    }

    private static SnapshotCheckPlanRequestResult Invalid(IReadOnlyDictionary<string, List<string>> errors) =>
        new(null, errors.ToDictionary(pair => pair.Key, pair => pair.Value.ToArray(), StringComparer.Ordinal));
}
