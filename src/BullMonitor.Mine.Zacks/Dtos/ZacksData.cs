namespace BullMonitor.Mine.Zacks.Dtos;

/// <summary>
/// Combined result of a single Zacks data fetch for one ticker.
/// Both endpoints are called in parallel; either may be null if that
/// endpoint is unavailable for the given symbol.
/// </summary>
internal sealed class ZacksRawData
{
    /// <summary>Quote feed data (rank, price, fundamentals).</summary>
    public ZacksQuoteEntryDto? Quote { get; init; }

    /// <summary>Chart data (price history, EPS estimates, EPS surprises).</summary>
    public ZacksChartDataDto? Chart { get; init; }
}
