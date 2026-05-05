namespace BullMonitor.Data.Analysis.Interfaces;

/// <summary>
/// Writes live and historical scores into the <c>StockScoreHistory</c> table
/// so that score velocity can be tracked over time.
/// </summary>
public interface IStockScoreSnapshotService
{
    /// <summary>
    /// Computes today's scores for every active stock and inserts them into the
    /// score-history table if no snapshot for today already exists.  Safe to re-run —
    /// a snapshot written once with live data is never silently overwritten.
    /// </summary>
    Task SnapshotAsync(CancellationToken cancellationToken, IProgress<(int Completed, int Total)>? progress = null);

    /// <summary>
    /// Walks the date range [<paramref name="from"/>, <paramref name="to"/>] in weekly steps,
    /// scoring all active stocks for each week using the provider data that was available
    /// on (or just before) that date.
    /// <para>
    /// By default (<paramref name="overwrite"/> = <see langword="false"/>) this is insert-only:
    /// any week that already has snapshot rows is skipped entirely.  This makes incremental
    /// backfills safe to re-run without corrupting snapshots that were already captured live.
    /// </para>
    /// <para>
    /// Set <paramref name="overwrite"/> = <see langword="true"/> only after a deliberate
    /// scoring-algorithm change that requires every baseline to be recalculated from scratch.
    /// </para>
    /// </summary>
    /// <param name="from">First date to process (inclusive).</param>
    /// <param name="to">Last date to process (inclusive).  Defaults to today.</param>
    /// <param name="overwrite">
    /// When <see langword="false"/> (default) existing snapshots are preserved.
    /// When <see langword="true"/> existing rows are deleted and recomputed.
    /// </param>
    /// <param name="progress">Optional progress reporter — reports (completed weeks, total weeks).</param>
    Task BackfillAsync(DateOnly from, DateOnly? to, CancellationToken cancellationToken, bool overwrite = false, IProgress<(int Completed, int Total)>? progress = null);
}
