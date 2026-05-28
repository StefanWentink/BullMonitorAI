namespace BullMonitor.Data.Abstractions.Interfaces;

/// <summary>
/// Marks a daily snapshot entity that supports dedup-aware sync.
/// When sync determines an incoming snapshot is unchanged, <see cref="LastCheckedOn"/>
/// is updated to today so re-runs skip the stock without re-fetching from the external API.
/// <para>
/// Implemented by <c>TipRanksRating</c>, <c>ZacksRating</c>, <c>FinvizSnapshot</c>.
/// </para>
/// </summary>
public interface IDailySnapshotEntity : IStockDateEntity
{
    /// <summary>
    /// The last date this stock was checked by the sync process,
    /// regardless of whether data changed. Null for legacy rows.
    /// </summary>
    DateOnly? LastCheckedOn { get; set; }
}
