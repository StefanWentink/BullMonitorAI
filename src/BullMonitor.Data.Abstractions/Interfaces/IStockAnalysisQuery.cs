using BullMonitor.Data.Abstractions.Models;

namespace BullMonitor.Data.Abstractions.Interfaces;

/// <summary>
/// Loads the latest rating snapshots and price for all active stocks within a staleness window.
/// The staleness cutoff is supplied by the caller so the service layer owns that policy.
/// </summary>
public interface IStockAnalysisQuery
{
    /// <summary>
    /// Returns a <see cref="StockAnalysisData"/> for every active stock.
    /// Snapshots older than <paramref name="stalenessCutoff"/> are excluded and their slot will be null.
    /// </summary>
    Task<List<StockAnalysisData>> GetAllActiveWithLatestData(
        DateOnly referenceDate,
        DateOnly stalenessCutoff,
        CancellationToken cancellationToken);

    /// <summary>
    /// Returns the <see cref="StockAnalysisData"/> for a single stock, or null when not found.
    /// </summary>
    Task<StockAnalysisData?> GetWithLatestData(
        string symbol,
        DateOnly referenceDate,
        DateOnly stalenessCutoff,
        CancellationToken cancellationToken);

    Task<StockAnalysisData?> GetWithLatestData(
        int stockId,
        DateOnly referenceDate,
        DateOnly stalenessCutoff,
        CancellationToken cancellationToken);

    /// <summary>
    /// Returns the closing price closest to the 252-trading-day (~1yr) and 63-trading-day (~3mo)
    /// lookback anchors for every active stock.  Used by <c>StockAnalysisService</c> to compute
    /// the Relative Strength percentile rank across the stock universe.
    /// Each anchor uses a ±10-calendar-day window around the nominal date to catch the nearest
    /// actual trading day.
    /// </summary>
    Task<Dictionary<int, (decimal? Price252d, decimal? Price63d)>> GetPriceAnchors(
        DateOnly referenceDate,
        CancellationToken cancellationToken);
}
