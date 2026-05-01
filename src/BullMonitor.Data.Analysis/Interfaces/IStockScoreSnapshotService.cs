namespace BullMonitor.Data.Analysis.Interfaces;

/// <summary>
/// Writes live and historical scores into the <c>StockScoreHistory</c> table
/// so that score velocity can be tracked over time.
/// </summary>
public interface IStockScoreSnapshotService
{
    /// <summary>
    /// Computes today's scores for every active stock and upserts them into
    /// the score-history table.  Idempotent — safe to re-run on the same calendar day.
    /// </summary>
    Task SnapshotAsync(CancellationToken cancellationToken, IProgress<(int Completed, int Total)>? progress = null);

    /// <summary>
    /// Recomputes scores for every active stock for each calendar day in
    /// [<paramref name="from"/>, <paramref name="to"/>] using the data that was available
    /// on each respective date, then upserts the results into the score-history table.
    /// <para>
    /// Call this whenever the scoring algorithm changes so that stored baselines
    /// remain comparable to live scores.  Days with no provider data produce no rows.
    /// </para>
    /// </summary>
    /// <param name="from">First date to recompute (inclusive).</param>
    /// <param name="to">Last date to recompute (inclusive).  Defaults to today.</param>
    /// <param name="progress">Optional progress reporter — reports (completed weeks, total weeks).</param>
    Task BackfillAsync(DateOnly from, DateOnly? to, CancellationToken cancellationToken, IProgress<(int Completed, int Total)>? progress = null);
}
