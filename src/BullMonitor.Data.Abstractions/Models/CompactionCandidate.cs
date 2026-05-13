namespace BullMonitor.Data.Abstractions.Models;

/// <summary>
/// Groups all snapshot records for a single stock within a single week.
/// Used by the compaction service to decide which record to keep and which to delete.
/// </summary>
/// <param name="StockId">The stock these records belong to.</param>
/// <param name="Records">All (Id, Date) pairs for this stock in the week, ordered by Date ascending.</param>
public record CompactionCandidate(int StockId, List<(long Id, DateOnly Date)> Records);
