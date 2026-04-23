namespace BullMonitor.Mine.Abstractions.Enums;

/// <summary>
/// Identifies the individual FINRA dataset sub-functions that can be requested via
/// <see cref="BullMonitor.Mine.Abstractions.Requests.DataSetCall"/>.
/// Pass one or more of these values when building an
/// <see cref="BullMonitor.Mine.Abstractions.Requests.ExternalApiRequest"/> for any Finra provider.
/// </summary>
public enum FinraDataSet
{
    /// <summary>
    /// <c>otcMarket/consolidatedShortInterest</c> — biweekly short-position snapshot
    /// per symbol (settlement date, DaysToCover, ChangePercent …).
    /// </summary>
    ConsolidatedShortInterest = 1,

    /// <summary>
    /// <c>otcMarket/regShoDaily</c> — daily short-volume ratio per symbol / venue.
    /// Multiple venue rows (B / Q / N) per trade date; aggregated to one row in the import service.
    /// </summary>
    ShortVolumeDaily = 2,

    /// <summary>
    /// <c>otcMarket/thresholdList</c> — Reg SHO threshold (persistent FTD) flag per symbol.
    /// Bulk cross-universe dataset; usually fetched without a symbol filter.
    /// </summary>
    ThresholdList = 3,
}
