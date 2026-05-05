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
    /// Returns a <see cref="StockAnalysisData"/> for every active stock.
    /// If data for the <paramref name="since"/> not available it return the next possible set
    /// </summary>
    Task<List<StockAnalysisData>> GetAllActiveWithLatestData(
        DateOnly since,
        CancellationToken cancellationToken);

    /// <summary>
    /// Returns <see cref="StockAnalysisData"/> for a targeted subset of active stocks by ID.
    /// Identical query shape to <see cref="GetAllActiveWithLatestData(DateOnly, DateOnly, CancellationToken)"/>
    /// but restricted to the supplied IDs — use when callers have already pre-screened candidates
    /// from the cached ranked-stocks list to avoid a duplicate full-universe load.
    /// </summary>
    Task<List<StockAnalysisData>> GetActiveByIdsWithLatestData(
        IReadOnlyCollection<int> stockIds,
        DateOnly referenceDate,
        DateOnly stalenessCutoff,
        CancellationToken cancellationToken);

    /// <summary>
    /// Returns two lookback price anchors for every active stock:
    /// <list type="bullet">
    ///   <item><c>Price252d</c> — closing price closest to 252 trading days (~1 yr) ago (±10 day window).</item>
    ///   <item><c>PriceLatest</c> — most recent closing price within the last 60 days of <paramref name="referenceDate"/>.</item>
    /// </list>
    /// The 12-month return <c>(PriceLatest − Price252d) / Price252d</c> is used to compute
    /// the Relative Strength percentile rank across the universe.
    /// </summary>
    Task<Dictionary<int, (decimal? Price252d, decimal? PriceLatest)>> GetPriceAnchors(
        DateOnly referenceDate,
        CancellationToken cancellationToken);

    /// <summary>
    /// Returns TipRanks analyst buy/hold/sell data for a single stock since <paramref name="cutoff"/>.
    /// Prefers <c>TipRanksConsensusSnapshots</c> (long-history weekly data from stocks_extra.analysts.consensus.month.all[])
    /// and falls back to daily <c>TipRanksRatings</c> snapshots when no consensus rows exist.
    /// </summary>
    Task<List<(DateOnly Date, int Buy, int Hold, int Sell)>> GetConsensusHistory(
        int stockId,
        DateOnly cutoff,
        CancellationToken cancellationToken);

    /// <summary>
    /// Groups all <c>TipRanksAnalystRating</c> rows by (AnalystName, AnalystFirm) and returns
    /// aggregate statistics per analyst. Cheap group-by query — does not load individual stocks.
    /// </summary>
    /// <param name="recentCutoff">Lower bound for counting recent buy ratings.</param>
    Task<List<(string AnalystName, string? AnalystFirm, double? SuccessRate, double? AvgReturn, int TotalRatings, int RecentBuyCount, int StocksCount, DateOnly MostRecentDate)>> GetAnalystLeaderboardData(
        DateOnly recentCutoff,
        CancellationToken cancellationToken);

    /// <summary>
    /// Returns individual buy-equivalent rating events since <paramref name="cutoff"/>,
    /// joined with the stock symbol and name, for populating the leaderboard accordion.
    /// </summary>
    Task<List<(string AnalystName, string Symbol, string Name, decimal? PriceTarget, decimal? PreviousPriceTarget, DateOnly RatingDate, string NewRating)>> GetAnalystRecentBuyPicks(
        DateOnly cutoff,
        CancellationToken cancellationToken);
}
