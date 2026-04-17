namespace BullMonitor.Mine.Abstractions.Finra;

/// <summary>
/// Wrapper returned by <c>FinraShortVolumeDailyProvider</c> for one symbol.
/// Contains the aggregated-per-day short volume records fetched from <c>regShoDaily</c>.
/// </summary>
public sealed class FinraShortVolumeResult
{
    public required string Symbol { get; init; }

    /// <summary>
    /// Aggregated daily records (one entry per trade date), most-recent-first.
    /// Multiple FINRA venue rows (B / Q / N) for the same date are summed into one entry.
    /// </summary>
    public IReadOnlyList<FinraShortVolumeDailyData> Records { get; init; } = [];
}
