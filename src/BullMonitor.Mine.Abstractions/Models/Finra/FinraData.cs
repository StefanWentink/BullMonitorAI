namespace BullMonitor.Mine.Abstractions.Finra;

/// <summary>
/// Combined per-symbol FINRA snapshot returned by a single <c>GetSnapshot</c> call.
/// Both datasets are fetched with an equality filter on the symbol so every stored
/// record for the symbol is included — deduplication is done per record in the import
/// service using individual settlement / trade date guards.
/// </summary>
public sealed class FinraData
{
    public required string Symbol { get; init; }

    /// <summary>
    /// All <c>consolidatedShortInterest</c> records returned for this symbol.
    /// Non-empty when the symbol is listed in the FINRA exchange dataset.
    /// </summary>
    public required IReadOnlyList<FinraShortInterestData> ShortInterests { get; init; }

    /// <summary>
    /// All <c>thresholdList</c> records returned for this symbol.
    /// Empty when the symbol has no current Reg SHO / Rule 4320 threshold entries.
    /// </summary>
    public IReadOnlyList<FinraThresholdListData> ThresholdLists { get; init; } = [];

    /// <summary>
    /// All <c>regShoDaily</c> short-volume records returned for this symbol,
    /// aggregated to one entry per trade date (venues summed).
    /// Empty when the dataset was not requested or the symbol has no records.
    /// </summary>
    public IReadOnlyList<FinraShortVolumeDailyData> ShortVolumeDaily { get; init; } = [];
}
