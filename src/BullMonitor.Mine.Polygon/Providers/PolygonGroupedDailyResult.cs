using BullMonitor.Mine.Abstractions;

namespace BullMonitor.Mine.Polygon.Providers;

/// <summary>
/// Result of a grouped-daily fetch: OHLCV bars for all US stocks on a single date.
/// Keyed by uppercase ticker symbol for O(1) lookup.
/// </summary>
public sealed class PolygonGroupedDailyResult
{
    /// <summary>The date these bars represent.</summary>
    public DateOnly Date { get; init; }

    /// <summary>OHLCV bars keyed by uppercase ticker symbol.</summary>
    public IReadOnlyDictionary<string, StockPriceData> Bars { get; init; }
        = new Dictionary<string, StockPriceData>();

    /// <summary>
    /// True when the Polygon API returned 403 Forbidden — typically because the free tier
    /// does not yet have data for the requested date. Callers should stop requesting later dates.
    /// </summary>
    public bool IsForbidden { get; init; }
}
