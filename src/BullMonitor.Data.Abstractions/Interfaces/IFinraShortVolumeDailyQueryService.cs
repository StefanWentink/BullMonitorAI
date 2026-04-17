using BullMonitor.Data.Abstractions.Entities;

namespace BullMonitor.Data.Abstractions.Interfaces;

/// <summary>
/// Read-only queries specific to the FINRA <c>regShoDaily</c> short-volume table.
/// </summary>
public interface IFinraShortVolumeDailyQueryService : IRatingQueryService<FinraShortVolumeDaily>
{
    /// <summary>
    /// Returns the trade dates from <paramref name="tradeDates"/> that are already stored
    /// for <paramref name="stockId"/>.  Used by the import service to skip duplicates.
    /// </summary>
    Task<List<DateOnly>> HasTradeDates(
        int stockId,
        ICollection<DateOnly> tradeDates,
        CancellationToken cancellationToken);
}
