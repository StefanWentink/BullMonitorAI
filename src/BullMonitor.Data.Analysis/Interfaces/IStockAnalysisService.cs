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
    /// Computes ranked scores for the entire active stock universe, bypassing the
    /// dashboard-optimized fast-path (top-N) tier. Intended for score-history
    /// snapshotting/backfill, where a full, complete universe is required rather
    /// than a partial subset intended for quick dashboard responses.
    /// </summary>
    /// <param name="referenceDate">Reference date. Defaults to today (UTC) when null.</param>
    Task<List<StockSummaryResult>> GetFullRankedStocks(DateOnly? referenceDate, CancellationToken cancellationToken);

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

    /// <summary>
    /// Returns stocks ranked by aggregated analyst conviction score.
    /// Only considers ratings from qualifying analysts (SR ≥ 60%, AR ≥ 30%) within
    /// the last 4 Monday-windows, with 6 months of history for detecting rating shifts.
    /// Each stock entry includes full traceability of contributing analysts and sub-scores.
    /// </summary>
    /// <param name="topN">Maximum number of stocks to return. Clamped to 5–100.</param>
    Task<List<StockAnalystConviction>> GetAnalystConviction(int topN, CancellationToken cancellationToken);

    /// <summary>
    /// Ranking momentum dashboard — scores stocks by TipRanks/Zacks rank trajectory
    /// over 4 weeks with price-relative context and recency-weighted deltas.
    /// </summary>
    Task<List<RankingMomentumEntry>> GetRankingMomentum(int topN, CancellationToken cancellationToken);

    /// <summary>
    /// Cross-metric conviction leaders — stocks scoring well across Overall Score,
    /// Analyst Conviction, and Ranking Momentum simultaneously.
    /// </summary>
    Task<List<ConvictionLeaderEntry>> GetConvictionLeaders(int topN, CancellationToken cancellationToken);
}
