using BullMonitor.Data.Abstractions.Entities;

namespace BullMonitor.Data.Abstractions.Interfaces;

/// <summary>
/// Read-only query service for <see cref="StockScoreHistory"/> snapshots.
/// Follows the query-service pattern (no mutations) — repositories handle writes.
/// </summary>
public interface IStockScoreHistoryQueryService
{
    /// <summary>
    /// Returns the top <paramref name="take"/> stock IDs ranked by their most recent
    /// <see cref="StockScoreHistory.ConvictionScore"/> descending, considering only
    /// snapshots no older than <paramref name="maxAgeDays"/> calendar days.
    /// Stocks without a <c>ConvictionScore</c> are excluded.
    /// </summary>
    Task<List<int>> GetTopStockIdsAsync(
        int take,
        int skip = 0,
        int maxAgeDays = 7,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the most recent snapshot for a single stock, or null when none exists
    /// within the last <paramref name="maxAgeDays"/> days.
    /// </summary>
    Task<StockScoreHistory?> GetLatestForStockAsync(
        int stockId,
        int maxAgeDays = 7,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns snapshots for a single stock within the last <paramref name="days"/> calendar days,
    /// ordered by <see cref="StockScoreHistory.SnapshotDate"/> ascending.
    /// </summary>
    Task<List<StockScoreHistory>> GetHistoryForStockAsync(
        int stockId,
        int days = 90,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the total count of distinct stocks that have at least one snapshot
    /// within the last <paramref name="maxAgeDays"/> days with a non-null ConvictionScore.
    /// </summary>
    Task<int> GetScoredStockCountAsync(
        int maxAgeDays = 7,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the most recent snapshot per stock across all history dates.
    /// Used to compute score velocity relative to the live computed score.
    /// When <paramref name="stockIds"/> is provided, only those stocks are returned.
    /// </summary>
    Task<Dictionary<int, StockScoreHistory>> GetLatestPerStockAsync(
        IReadOnlyCollection<int>? stockIds = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// For each stock, returns the most recent snapshot on or before <paramref name="latestAllowed"/>,
    /// searching back up to <paramref name="searchWindowDays"/> additional days.
    /// Used by the rising-scores signal so that a gap on exactly day −14 falls back to −15, −16, etc.
    /// </summary>
    Task<Dictionary<int, StockScoreHistory>> GetClosestPastPerStockAsync(
        DateOnly latestAllowed,
        int searchWindowDays,
        IReadOnlyCollection<int>? stockIds = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns snapshots within the last <paramref name="days"/> calendar days,
    /// ordered by <c>SnapshotDate</c> ascending. Used for OLS-based score-velocity computation.
    /// When <paramref name="stockIds"/> is provided, only those stocks are returned.
    /// </summary>
    Task<IReadOnlyList<StockScoreHistory>> GetRecentWindowAllAsync(
        int days,
        IReadOnlyCollection<int>? stockIds = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns snapshots for the specified date range, grouped by StockId, ordered by SnapshotDate ascending within each group.
    /// Used for velocity computation: fetch prior N days of snapshots to compute OLS slope before inserting new snapshot.
    /// </summary>
    /// <param name="targetDate">The date for which new snapshot is being created (excluded from results).</param>
    /// <param name="lookbackDays">Number of days to look back from targetDate.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<Dictionary<int, List<StockScoreHistory>>> GetWindowForVelocityAsync(
        DateOnly targetDate,
        int lookbackDays,
        CancellationToken cancellationToken = default);
}
