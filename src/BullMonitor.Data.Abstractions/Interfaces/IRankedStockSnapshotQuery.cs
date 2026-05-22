using BullMonitor.Data.Abstractions.Models;

namespace BullMonitor.Data.Abstractions.Interfaces;

/// <summary>
/// Fast dashboard query — returns pre-computed scores with stock metadata.
/// Single SQL round-trip. No re-scoring. Used by the ranked-list API endpoint.
/// </summary>
public interface IRankedStockSnapshotQuery
{
    /// <summary>
    /// Returns the latest snapshot per active stock joined with stock metadata,
    /// ordered by FinalScore descending.
    /// </summary>
    Task<List<RankedStockSnapshot>> GetRankedSnapshotsAsync(
        int maxAgeDays = 7,
        CancellationToken cancellationToken = default);
}
