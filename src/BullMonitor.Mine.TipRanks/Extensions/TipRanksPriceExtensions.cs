using System.Globalization;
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

    /// <summary>
    /// Maps the <c>priceHistory</c> array from the stock-historical-prices payload
    /// to a list of <see cref="StockPriceData"/> instances.
    /// Bars with a missing date or close price are skipped.
    /// </summary>
    internal static IReadOnlyList<StockPriceData> ToPriceHistory(
        this TipRanksStockPayloadDto stock,
        string symbol)
    {
        if (stock.PriceHistory is null or { Count: 0 })
            return [];

        var results = new List<StockPriceData>(stock.PriceHistory.Count);

        foreach (var bar in stock.PriceHistory)
        {
            if (bar.Date is null || bar.Close is null)
                continue;

            if (!DateOnly.TryParse(bar.Date, out var date))
                continue;

            var close = bar.Close.Value;
            var open = bar.Open ?? close;
            var high = bar.High ?? close;
            var low = bar.Low ?? close;

            results.Add(new StockPriceData
            {
                Symbol = symbol,
                Date = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
                Open = open,
                High = high,
                Low = low,
                Close = close,
                AdjustedClose = close,
                Volume = bar.Volume ?? 0L,
            });
        }

        return results;
    }

    /// <summary>
    /// Maps the <c>priceHistory</c> array from the stock-historical-prices payload
    /// to a list of <see cref="StockPriceData"/> instances.
    /// Bars with a missing date or close price are skipped.
    /// </summary>
    internal static IReadOnlyList<StockPriceData> ToPriceHistory(
        this TipRanksStockExtraDto stock,
        string symbol)
    {
        if (stock.Prices?.Prices is null or { Count: 0 })
            return [];

        var prices = stock.Prices?.Prices ?? [];

        var results = new List<StockPriceData>(prices.Count);

        foreach (var price in prices)
        {
            if (price.Date is null || price.Close is null)
                continue;

            if (!DateTime.TryParse(price.Date!.Split('T', StringSplitOptions.RemoveEmptyEntries)[0], CultureInfo.CurrentCulture, out var date))
                continue;

            var close = price.Close.Value;
            var open = price.Open ?? close;
            var high = price.High ?? close;
            var low = price.Low ?? close;

            results.Add(new StockPriceData
            {
                Symbol = symbol,
                Date = date,
                Open = (decimal)open,
                High = (decimal)high,
                Low = (decimal)low,
                Close = (decimal)close,
                AdjustedClose = (decimal)close,
                Volume = price.Volume ?? 0L,
            });
        }

        return results;
    }
}
