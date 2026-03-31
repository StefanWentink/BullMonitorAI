using BullMonitor.Common.Enums;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.TipRanks.Dtos;

namespace BullMonitor.Mine.TipRanks.Extensions;

internal static class TipRanksPriceExtensions
{
    /// <summary>
    /// Maps the open-session quote from the stock-forecast payload to a
    /// <see cref="StockPriceData"/> instance.  Returns <c>null</c> when no
    /// price is available.
    /// </summary>
    /// <remarks>
    /// TipRanks only exposes the current session price (no separate OHLC bars),
    /// so Open / High / Low / Close / AdjustedClose are all set to the same value.
    /// </remarks>
    internal static StockPriceData? ToLatestPrice(
        this TipRanksStockPayloadDto stock,
        string symbol)
    {
        var price = stock.Quotes?.Open?.Price;
        if (price is null) return null;

        return new StockPriceData
        {
            Symbol = symbol,
            Date = DateTime.UtcNow.Date,
            Open = price.Value,
            High = price.Value,
            Low = price.Value,
            Close = price.Value,
            AdjustedClose = price.Value,
            Volume = stock.Quotes!.Open!.Volume ?? 0L,
        };
    }

    /// <summary>
    /// Builds a <see cref="StockPriceResult"/> wrapping the current quote.
    /// </summary>
    internal static StockPriceResult ToStockPriceResult(
        this TipRanksPayloadModelsDto? models,
        string symbol,
        ProviderName providerName)
    {
        var stock = models?.Stocks?.FirstOrDefault(
            s => string.Equals(s.Ticker, symbol, StringComparison.OrdinalIgnoreCase));

        var price = stock?.ToLatestPrice(symbol);

        return new StockPriceResult
        {
            Symbol = symbol,
            ProviderName = providerName,
            Prices = price is null ? [] : [price],
            IsSuccess = true,
        };
    }
}
