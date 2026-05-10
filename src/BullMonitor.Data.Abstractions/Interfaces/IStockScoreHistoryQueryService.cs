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
    /// <param name="take">Number of stock IDs to return.</param>
    /// <param name="skip">Number of stock IDs to skip (for paging).</param>
    /// <param name="maxAgeDays">Maximum age of the snapshot in calendar days (default 7).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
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
    /// Useful for knowing the universe size without fetching all IDs.
    /// </summary>
    Task<int> GetScoredStockCountAsync(
        int maxAgeDays = 7,
        CancellationToken cancellationToken = default);
}
