using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Zacks.Dtos;

namespace BullMonitor.Mine.Zacks.Extensions;

internal static class ZacksPriceExtensions
{
    /// <summary>
    /// Maps today's quote from the Zacks quote feed to a <see cref="StockPriceData"/> snapshot.
    /// Uses sungard source for OHLCV (open/high/low/volume) and top-level last price as close.
    /// </summary>
    internal static StockPriceData? ToLatestPrice(this ZacksQuoteEntryDto dto, string symbol)
    {
        var close = ZacksParsingHelper.ParseDecimal(dto.Last);
        if (close is null) return null;

        var sungard = dto.Source?.Sungard;

        var open = ZacksParsingHelper.ParseDecimal(sungard?.Open) ?? close.Value;
        var high = ZacksParsingHelper.ParseDecimal(sungard?.DayHigh) ?? close.Value;
        var low = ZacksParsingHelper.ParseDecimal(sungard?.DayLow) ?? close.Value;
        var volume = ZacksParsingHelper.ParseLong(dto.Volume) ?? 0L;

        return new StockPriceData
        {
            Symbol = symbol,
            Date = DateOnly.FromDateTime(DateTime.UtcNow.Date),
            Open = open,
            High = high,
            Low = low,
            Close = close.Value,
            AdjustedClose = close.Value,
            Volume = volume
        };
    }

    /// <summary>
    /// Maps the chart data's daily_price series to a list of <see cref="StockPriceData"/> points
    /// filtered to the requested date range. Only close prices are available; OHLC are all set
    /// to the close value and volume is 0.
    /// </summary>
    internal static List<StockPriceData> ToPriceHistory(
        this ZacksChartDataDto dto,
        string symbol,
        DateOnly startDate,
        DateOnly endDate)
    {
        if (dto.DailyPrice is null) return [];

        var result = new List<StockPriceData>(dto.DailyPrice.Count);

        foreach (var (dateStr, priceStr) in dto.DailyPrice)
        {
            var date = ZacksParsingHelper.ParseDate(dateStr);
            if (date is null) continue;
            if (date < startDate || date > endDate) continue;

            var price = ZacksParsingHelper.ParseDecimal(priceStr);
            if (price is null) continue;

            result.Add(new StockPriceData
            {
                Symbol = symbol,
                Date = date.Value,
                Open = price.Value,
                High = price.Value,
                Low = price.Value,
                Close = price.Value,
                AdjustedClose = price.Value,
                Volume = 0
            });
        }

        result.Sort((a, b) => a.Date.CompareTo(b.Date));
        return result;
    }
}
