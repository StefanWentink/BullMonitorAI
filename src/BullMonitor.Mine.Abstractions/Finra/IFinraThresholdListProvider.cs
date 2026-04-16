namespace BullMonitor.Mine.Abstractions.Finra;

/// <summary>
/// Bulk provider for the FINRA <c>thresholdList</c> dataset.
/// Unlike per-symbol providers this fetches ALL threshold-list entries across the full
/// universe in paginated batches and returns them as a flat list for the import service
/// to match against the local stock universe.
/// </summary>
public interface IFinraThresholdListProvider
{
    /// <summary>
    /// Returns all threshold-list records with a <c>tradeDate</c> strictly after
    /// <paramref name="fromDate"/>, fetching pages of 500 until the response is no longer full.
    /// </summary>
    Task<IReadOnlyList<FinraThresholdListData>> FetchSinceAsync(
        DateOnly fromDate,
        CancellationToken cancellationToken);
}
