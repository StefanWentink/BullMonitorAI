namespace BullMonitor.Services.Stock.Interfaces;

/// <summary>
/// Orchestrates weekly compaction of rating snapshot tables (TipRanksRating, ZacksRating).
/// Reduces daily snapshots to one record per stock per week, dated Monday.
/// </summary>
public interface ISnapshotCompactionService
{
    /// <summary>
    /// Compacts the previous week only (last Monday → last Sunday).
    /// Intended to run on Monday morning after rating sync completes.
    /// </summary>
    Task<SnapshotCompactionResult> CompactPreviousWeek(CancellationToken cancellationToken);

    /// <summary>
    /// Compacts all historical weeks (everything before the current week).
    /// One-time migration operation.
    /// </summary>
    Task<SnapshotCompactionResult> CompactAll(CancellationToken cancellationToken);
}

/// <summary>
/// Summary of a compaction run.
/// </summary>
/// <param name="TipRanksDeleted">Total TipRanksRating records deleted.</param>
/// <param name="ZacksDeleted">Total ZacksRating records deleted.</param>
/// <param name="FinvizDeleted">Total FinvizSnapshot records deleted.</param>
/// <param name="ConsensusDeleted">Total TipRanksConsensusSnapshot records deleted.</param>
/// <param name="WeeksProcessed">Number of distinct weeks that had compaction work.</param>
public record SnapshotCompactionResult(int TipRanksDeleted, int ZacksDeleted, int FinvizDeleted, int ConsensusDeleted, int WeeksProcessed);
