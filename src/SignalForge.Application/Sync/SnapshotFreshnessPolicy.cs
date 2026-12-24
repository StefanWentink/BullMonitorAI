namespace SignalForge.Application.Sync;

/// <summary>Defines an explicitly selected freshness interval for one source and dataset.</summary>
public sealed record SnapshotFreshnessPolicy
{
    public SnapshotFreshnessPolicy(string source, string dataset, TimeSpan refreshInterval)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        ArgumentException.ThrowIfNullOrWhiteSpace(dataset);
        if (refreshInterval <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(refreshInterval), "A refresh interval must be greater than zero.");
        }

        Source = source;
        Dataset = dataset;
        RefreshInterval = refreshInterval;
    }

    public string Source { get; }
    public string Dataset { get; }
    public TimeSpan RefreshInterval { get; }

    public DateTimeOffset GetNextDueAt(SnapshotCheckScope scope, DateTimeOffset lastSuccessfulCheckAt)
    {
        ArgumentNullException.ThrowIfNull(scope);
        if (!string.Equals(scope.Source, Source, StringComparison.Ordinal) ||
            !string.Equals(scope.Dataset, Dataset, StringComparison.Ordinal))
        {
            throw new ArgumentException("Freshness policy does not match the snapshot source and dataset.", nameof(scope));
        }

        try
        {
            return lastSuccessfulCheckAt.Add(RefreshInterval);
        }
        catch (ArgumentOutOfRangeException)
        {
            throw new ArgumentOutOfRangeException(
                nameof(lastSuccessfulCheckAt),
                lastSuccessfulCheckAt,
                "The freshness interval exceeds the supported date range.");
        }
    }
}
