using BullMonitor.Data.Analysis.Models;

namespace BullMonitor.Data.Analysis.Interfaces;

public interface IStockAnalysisService
{
    /// <summary>
    /// Returns all active stocks ranked by OverallScore descending.
    /// Stocks with no data across all providers are included but sorted last.
    /// </summary>
    /// <param name="referenceDate">Reference date. Defaults to today (UTC) when null.</param>
    Task<List<StockSummaryResult>> GetRankedStocks(DateOnly? referenceDate, CancellationToken cancellationToken);

    /// <summary>
    /// Returns all active stocks ranked by OverallScore descending.
    /// Stocks with no data across all providers are included but sorted last.
    /// </summary>
    /// <param name="referenceDate">Get a certain historic point for which, if the data s missing it takes the first available data point.</param>
    Task<List<StockSummaryResult>> GetRankedStocksSince(DateOnly referenceDate, CancellationToken cancellationToken);

    /// <summary>Returns the full analysis for a single stock by symbol, or null when not found.</summary>
    Task<StockDetailResult?> GetStockAnalysis(string symbol, DateOnly? referenceDate, CancellationToken cancellationToken);

    /// <summary>Returns the full analysis for a single stock by integer ID, or null when not found.</summary>
    Task<StockDetailResult?> GetStockAnalysis(int stockId, DateOnly? referenceDate, CancellationToken cancellationToken);

    /// <summary>
    /// Returns aggregate stats over all active stocks that have a TipRanks snapshot.
    /// Counts are: total scoreable, total with an OverallScore, high-conviction (≥ 70) and
    /// the average OverallScore across all scored stocks.
    /// </summary>
    Task<AnalysisStatsResult> GetStats(DateOnly? referenceDate, CancellationToken cancellationToken);

    /// <summary>
    /// Returns up to <paramref name="topN"/> active stocks ranked by OverallScore improvement
    /// over the last <paramref name="lookbackDays"/> calendar days.
    /// Only stocks with TipRanks data in both the current and historical snapshot are considered.
    /// </summary>
    Task<List<StockRiserResult>> GetRisers(DateOnly? referenceDate, int lookbackDays, int topN, CancellationToken cancellationToken);

    /// <summary>
    /// Returns a ranked list of stocks with strong upward momentum signals,
    /// ordered by composite MomentumScore descending.
    /// Signals detected: SmartScore lift, Zacks rank improvement, PT velocity from
    /// quality analysts, analyst consensus shift, EPS beat streak setup,
    /// short-squeeze build-up.  Multi-signal stocks receive a combo bonus.
    /// </summary>
    /// <param name="topN">Maximum number of entries to return. Clamped to 5–100.</param>
    Task<List<MomentumWatchEntry>> GetMomentumWatch(int topN, CancellationToken cancellationToken);

    /// <summary>
    /// Returns a ranked leaderboard of analysts by quality score (success rate × average return).
    /// Groups all TipRanksAnalystRating rows cross-stock — no per-stock scoring is run.
    /// </summary>
    /// <param name="topN">Maximum number of analysts to return. Default: 25.</param>
    Task<List<AnalystLeaderboardEntry>> GetAnalystLeaderboard(int topN, CancellationToken cancellationToken);

    /// <summary>
    /// Returns up to <paramref name="topN"/> active stocks ranked by the
    /// <c>MlForwardMomentum</c> contributor score descending — the composite probability
    /// (Outperformer 50% + MarketRelative 20% + ConsensusMomentum 30%) that each stock
    /// will be a top-quintile 28-day relative performer.
    /// Returns an empty list when the contributor is not loaded (no trained models on disk).
    /// </summary>
    /// <param name="topN">Maximum entries to return. Clamped to 5–200.</param>
    Task<List<MlLeaderboardEntry>> GetMlLeaderboard(int topN, CancellationToken cancellationToken);

    /// <summary>
    /// Returns the single highest-conviction stock recommendation for the next 3 months.
    /// Scored by combining OverallScore, ML forward momentum and analyst conviction.
    /// Only Diamond and Catalyst-profile stocks with sufficient quality are considered.
    /// Returns null when no qualifying stock exists.
    /// </summary>
    Task<ConvictionPickResult?> GetConvictionPick(CancellationToken cancellationToken);
}
