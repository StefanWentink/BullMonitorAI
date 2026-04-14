using System.Text.Json.Serialization;
using BullMonitor.Mine.Abstractions;

namespace BullMonitor.Mine.FinancialModelingPrep.Extensions;

/// <summary>
/// Extension methods for FMP historical price response parsing
/// </summary>
internal static class FmpHistoricalPriceExtensions
{
    /// <summary>
    /// Converts FMP historical price data to StockPriceData list
    /// </summary>
    public static List<StockPriceData> ToStockPrices(
        this FmpHistoricalPriceResponse response,
        string symbol)
    {
        var prices = new List<StockPriceData>();

        if (response.Historical == null || response.Historical.Length == 0)
        {
            return prices;
        }

        foreach (var daily in response.Historical)
        {
            if (!daily.Date.HasValue)
            {
                continue;
            }

            prices.Add(new StockPriceData
            {
                Symbol = symbol,
                Date = DateOnly.FromDateTime(daily.Date.Value),
                Open = daily.Open ?? 0,
                High = daily.High ?? 0,
                Low = daily.Low ?? 0,
                Close = daily.Close ?? 0,
                AdjustedClose = daily.AdjClose ?? daily.Close ?? 0,
                Volume = daily.Volume ?? 0
            });
        }

        return prices.OrderBy(p => p.Date).ToList();
    }

    /// <summary>
    /// Converts FMP quote to latest stock price
    /// </summary>
    public static StockPriceData? ToLatestPrice(this FmpQuote quote)
    {
        if (quote.Symbol == null || quote.Price == null)
        {
            return null;
        }

        return new StockPriceData
        {
            Symbol = quote.Symbol,
            Date = DateOnly.FromDateTime(DateTime.UtcNow.Date),
            Open = quote.Open ?? quote.Price ?? 0,
            High = quote.DayHigh ?? quote.Price ?? 0,
            Low = quote.DayLow ?? quote.Price ?? 0,
            Close = quote.Price ?? 0,
            AdjustedClose = quote.Price ?? 0,
            Volume = quote.Volume ?? 0
        };
    }
}

#region Internal DTOs for FMP Historical Price API

internal sealed class FmpHistoricalPriceResponse
{
    [JsonPropertyName("symbol")]
    public string? Symbol { get; set; }

    [JsonPropertyName("historical")]
    public FmpHistoricalPrice[]? Historical { get; set; }
}

internal sealed class FmpHistoricalPrice
{
    [JsonPropertyName("date")]
    public DateTime? Date { get; set; }

    [JsonPropertyName("open")]
    public decimal? Open { get; set; }

    [JsonPropertyName("high")]
    public decimal? High { get; set; }

    [JsonPropertyName("low")]
    public decimal? Low { get; set; }

    [JsonPropertyName("close")]
    public decimal? Close { get; set; }

    [JsonPropertyName("adjClose")]
    public decimal? AdjClose { get; set; }

    [JsonPropertyName("volume")]
    public long? Volume { get; set; }

    [JsonPropertyName("unadjustedVolume")]
    public long? UnadjustedVolume { get; set; }

    [JsonPropertyName("change")]
    public decimal? Change { get; set; }

    [JsonPropertyName("changePercent")]
    public decimal? ChangePercent { get; set; }

    [JsonPropertyName("vwap")]
    public decimal? Vwap { get; set; }

    [JsonPropertyName("changeOverTime")]
    public decimal? ChangeOverTime { get; set; }
}

internal sealed class FmpQuote
{
    [JsonPropertyName("symbol")]
    public string? Symbol { get; set; }

    [JsonPropertyName("price")]
    public decimal? Price { get; set; }

    [JsonPropertyName("volume")]
    public long? Volume { get; set; }

    [JsonPropertyName("open")]
    public decimal? Open { get; set; }

    [JsonPropertyName("dayLow")]
    public decimal? DayLow { get; set; }

    [JsonPropertyName("dayHigh")]
    public decimal? DayHigh { get; set; }

    [JsonPropertyName("previousClose")]
    public decimal? PreviousClose { get; set; }

    [JsonPropertyName("change")]
    public decimal? Change { get; set; }

    [JsonPropertyName("changesPercentage")]
    public decimal? ChangesPercentage { get; set; }

    [JsonPropertyName("timestamp")]
    public long? Timestamp { get; set; }
}

#endregion
