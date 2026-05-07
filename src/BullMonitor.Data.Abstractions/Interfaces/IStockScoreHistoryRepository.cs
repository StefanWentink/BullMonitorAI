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
    /// Any existing row for the same <c>(StockId, SnapshotDate)</c> is replaced.
    /// Use only when an intentional algorithm recalibration requires overwriting existing data.
    /// </summary>
    Task UpsertAsync(IReadOnlyList<StockScoreHistory> snapshots, CancellationToken cancellationToken);

    /// <summary>
    /// Inserts snapshots for a single calendar day, skipping any <c>(StockId, SnapshotDate)</c>
    /// pair that already exists.  This is the safe default for live weekly snapshots and
    /// incremental backfills — existing rows are never touched, ensuring that a snapshot
    /// computed with live data at the time it was taken is never silently overwritten.
    /// </summary>
    /// <returns>The number of rows actually inserted (skipped rows are not counted).</returns>
    Task<int> InsertNewAsync(IReadOnlyList<StockScoreHistory> snapshots, CancellationToken cancellationToken);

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

    /// <summary>
    /// Returns snapshots for the specified date range, grouped by StockId, ordered by SnapshotDate ascending within each group.
    /// Used for velocity computation: fetch prior N days of snapshots to compute OLS slope before inserting new snapshot.
    /// <para>
    /// Velocity window requirements (from four-pillar design):
    /// - Foundation: 60 days (quarterly changes, longer window for stable slope)
    /// - Trajectory: 20 days (recognition building, medium window)
    /// - Timing: 5 days (fresh edges, short window for responsiveness)
    /// - Environment: 10 days (technical setup, medium-short window)
    /// </para>
    /// </summary>
    /// <param name="targetDate">The date for which new snapshot is being created (excluded from results).</param>
    /// <param name="lookbackDays">Number of days to look back from targetDate (e.g., 60 for Foundation velocity).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Dictionary keyed by StockId, each value is a list of snapshots ordered by date ascending.</returns>
    Task<Dictionary<int, List<StockScoreHistory>>> GetWindowForVelocityAsync(
        DateOnly targetDate,
        int lookbackDays,
        CancellationToken cancellationToken);
}
