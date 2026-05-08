using BullMonitor.Mine.Abstractions.Interfaces;

namespace BullMonitor.Mine.Abstractions.YahooFinance;

/// <summary>
/// Yahoo Finance data payload — price data only.
/// Rating data was removed as TipRanks is the authoritative rating source.
/// </summary>
public sealed class YahooFinanceData : IProviderData<StockPriceData>
{
    /// <summary>
    /// Returns the latest price as the snapshot for provider availability checks.
    /// </summary>
    public StockPriceData? Snapshot => LatestPrice;

    /// <summary>Latest session price extracted from the chart endpoint meta.</summary>
    public StockPriceData? LatestPrice { get; init; }

    /// <summary>Historical OHLCV data from the Yahoo Finance chart endpoint.</summary>
    public IReadOnlyList<StockPriceData> PriceHistory { get; init; } = [];
}
