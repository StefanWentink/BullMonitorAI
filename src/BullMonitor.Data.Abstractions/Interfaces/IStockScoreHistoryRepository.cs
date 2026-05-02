using BullMonitor.Data.Abstractions.Entities;

namespace BullMonitor.Data.Abstractions.Interfaces;

/// <summary>
/// Persistence contract for daily score snapshots.
/// Implementations live in <c>BullMonitor.Data.EF</c>.
/// </summary>
public interface IStockScoreHistoryRepository
{
    /// <summary>
    /// Upserts a batch of snapshots for a single calendar day.
    /// Any existing row for the same <c>(StockId, SnapshotDate)</c> is replaced,
    /// making the operation idempotent.
    /// </summary>
    Task UpsertAsync(IReadOnlyList<StockScoreHistory> snapshots, CancellationToken cancellationToken);

    /// <summary>
    /// Returns the most recent snapshot per stock across all history dates.
    /// Used to compute score velocity relative to the live computed score.
    /// </summary>
    Task<Dictionary<int, StockScoreHistory>> GetLatestPerStockAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Returns snapshots for a single stock ordered by date ascending,
    /// limited to the most recent <paramref name="days"/> calendar days.
    /// </summary>
    Task<List<StockScoreHistory>> GetForStockAsync(int stockId, int days, CancellationToken cancellationToken);

    /// <summary>
    /// For each stock, returns the most recent snapshot on or before <paramref name="latestAllowed"/>,
    /// searching back up to <paramref name="searchWindowDays"/> additional days.
    /// Used by the rising-scores signal so that a gap on exactly day −14 falls back to −15, −16, etc.
    /// </summary>
    Task<Dictionary<int, StockScoreHistory>> GetClosestPastPerStockAsync(
        DateOnly latestAllowed,
        int searchWindowDays,
        CancellationToken cancellationToken);

    /// <summary>
    /// Returns all snapshots for all stocks within the last <paramref name="days"/> calendar days,
    /// ordered by <c>SnapshotDate</c> ascending.  Used for OLS-based score-velocity computation.
    /// </summary>
    Task<IReadOnlyList<StockScoreHistory>> GetRecentWindowAllAsync(int days, CancellationToken cancellationToken);
}
