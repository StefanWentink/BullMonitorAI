using BullMonitor.Data.Abstractions.Entities;

namespace BullMonitor.Data.Abstractions.Interfaces;

/// <summary>
/// Mutation-only persistence contract for daily score snapshots.
/// Read operations are on <see cref="IStockScoreHistoryQueryService"/>.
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
}
