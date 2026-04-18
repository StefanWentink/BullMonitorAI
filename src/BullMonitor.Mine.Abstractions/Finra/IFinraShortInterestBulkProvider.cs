namespace BullMonitor.Mine.Abstractions.Finra;

/// <summary>
/// Bulk provider for the FINRA <c>otcMarket/name/consolidatedShortInterest</c> dataset.
/// <para>
/// Despite the <c>otcMarket</c> group name, this dataset covers <b>NYSE and NASD
/// exchange-listed stocks</b> — it is the authoritative FINRA biweekly short-interest
/// publication (~5 500 rows / settlement date, ~2.3 MB).
/// </para>
/// <para>
/// Fetches all records since a given settlement date in a single paginated call,
/// returning them as a flat list for the import service to match against the local
/// stock universe in-memory. No per-symbol API calls required.
/// </para>
/// </summary>
public interface IFinraShortInterestBulkProvider
{
    /// <summary>
    /// Returns all consolidated short-interest records with a settlement date strictly
    /// after <paramref name="fromDate"/>, fetching pages of 5 000 until the response
    /// is no longer full.
    /// </summary>
    Task<IReadOnlyList<FinraShortInterestData>> FetchSinceAsync(
        DateOnly fromDate,
        CancellationToken cancellationToken);
}
