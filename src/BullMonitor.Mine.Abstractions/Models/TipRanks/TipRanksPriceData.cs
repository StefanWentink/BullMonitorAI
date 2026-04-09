using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Interfaces;

namespace BullMonitor.Mine.Abstractions.TipRanks;

/// <summary>
/// Price-focused TipRanks data payload returned by <c>TipRanksPriceProvider</c>.
/// Contains the latest session price and the full OHLCV history sourced from the
/// <c>stock-historical-prices/payload.json</c> endpoint.
/// </summary>
public sealed class TipRanksPriceData : IProviderData<StockPriceData>
{
    /// <inheritdoc/>
    /// <remarks>The most-recent bar in <see cref="PriceHistory"/>, or the current-session quote.</remarks>
    public StockPriceData? Snapshot => LatestPrice;

    /// <summary>Current-session price (Open/High/Low/Close all equal the last trade price).</summary>
    public StockPriceData? LatestPrice { get; init; }

    /// <summary>Historical OHLCV bars from the TipRanks stock-historical-prices endpoint.</summary>
    public IReadOnlyList<StockPriceData> PriceHistory { get; init; } = [];
}
