using BullMonitor.Mine.Abstractions.Finra;

namespace BullMonitor.Mine.Abstractions.Interfaces;

/// <summary>
/// Bulk provider for FINRA short-interest data.
/// Returns ALL symbols for settlement dates after <paramref name="sinceAccountingDate"/>
/// in a single API call (≈5 500 rows, ≈2.3 MB). Callers filter to their stock universe
/// in-memory.
/// </summary>
public interface IFinraBulkProvider
{
    /// <summary>
    /// Downloads all <c>consolidatedShortInterest</c> records where
    /// <c>accountingYearMonthNumber</c> is strictly greater than <paramref name="sinceAccountingDate"/>.
    /// </summary>
    /// <param name="sinceAccountingDate">YYYYMMDD string, e.g. "20250101".</param>
    Task<IReadOnlyList<FinraShortInterestData>> GetShortInterestSince(
        string sinceAccountingDate,
        CancellationToken cancellationToken);

    /// <summary>
    /// Downloads all <c>thresholdList</c> records where
    /// <c>tradeDate</c> is strictly greater than <paramref name="sinceTradeDate"/>.
    /// Returns only stocks with persistent fails-to-deliver (Reg SHO / Rule 4320).
    /// </summary>
    /// <param name="sinceTradeDate">YYYYMMDD string, e.g. "20250101".</param>
    Task<IReadOnlyList<FinraThresholdListData>> GetThresholdListSince(
        string sinceTradeDate,
        CancellationToken cancellationToken);
}
