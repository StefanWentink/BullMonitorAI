namespace BullMonitor.Data.Abstractions.Interfaces;

/// <summary>
/// Compacts daily rating snapshots into weekly records (one per stock per week, dated Monday).
/// Implemented per entity type (TipRanksRating, ZacksRating).
/// </summary>
public interface IRatingCompactionService<T>
    where T : class
{
    /// <summary>
    /// Returns distinct snapshot dates that are not a Monday and not in the current week.
    /// These dates indicate which weeks have compaction work to do.
    /// </summary>
    Task<List<DateOnly>> GetNonMondayDatesExcludingCurrentWeek(CancellationToken cancellationToken);

    /// <summary>
    /// Returns compaction candidates for a specific week: all records in [monday, monday+7)
    /// grouped by stock, but only groups that contain at least one non-Monday date.
    /// </summary>
    Task<List<Models.CompactionCandidate>> GetCompactionCandidates(
        DateOnly weekMonday, CancellationToken cancellationToken);

    /// <summary>
    /// Executes compaction for a single week: for each stock group, keeps one record
    /// (on Monday) and deletes the rest. Returns total records deleted.
    /// </summary>
    Task<int> CompactWeek(DateOnly weekMonday, CancellationToken cancellationToken);
}
