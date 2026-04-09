using BullMonitor.Data.Abstractions.Entities;

namespace BullMonitor.Data.Abstractions.Models;

/// <summary>
/// Raw data bag returned from the database for a single active stock.
/// All rating snapshots are the latest available within the configured staleness window.
/// A null snapshot means no fresh data exists for that provider.
/// </summary>
public class StockAnalysisData
{
    public required Stock Stock { get; init; }
    public ZacksRating? LatestZacks { get; init; }
    public TipRanksRating? LatestTipRanks { get; init; }
    public StockPrice? LatestPrice { get; init; }
    public FmpRating? LatestFmp { get; init; }
    public YahooRating? LatestYahoo { get; init; }

    /// <summary>
    /// Relative Strength percentile rank (1–100) pre-computed across the full active stock
    /// universe by <c>StockAnalysisService</c>.  Null for single-stock detail queries where
    /// cross-stock ranking context is unavailable.
    /// </summary>
    public double? RsRating { get; set; }
}
