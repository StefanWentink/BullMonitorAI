namespace BullMonitor.Mine.Abstractions.Finra;

/// <summary>
/// Bulk provider for the FINRA <c>otcMarket/name/thresholdList</c> dataset.
/// Fetches all OTC threshold-list entries in paginated batches and returns them
/// as a flat list for the import service to match against the local stock universe.
/// Exchange-listed (NYSE/Nasdaq) Reg SHO data is not available via the FINRA Query API.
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
