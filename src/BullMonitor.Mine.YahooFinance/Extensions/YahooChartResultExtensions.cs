using System.Text.Json.Serialization;
using BullMonitor.Mine.Abstractions;

namespace BullMonitor.Mine.YahooFinance.Extensions;

/// <summary>
/// Extension methods for YahooChartResult to parse stock price data
/// </summary>
internal static class YahooChartResultExtensions
{
    /// <summary>
    /// Parses historical stock prices from Yahoo Finance chart result
    /// </summary>
    /// <param name="result">The Yahoo Finance chart result</param>
    /// <param name="symbol">Stock symbol</param>
    /// <returns>List of parsed stock price data</returns>
    public static List<StockPriceData> ToStockPrices(this YahooChartResult result, string symbol)
    {
        var prices = new List<StockPriceData>();

        if (result.Timestamp == null || result.Indicators?.Quote == null || result.Indicators.Quote.Length == 0)
        {
            return prices;
        }

        var timestamps = result.Timestamp;
        var quote = result.Indicators.Quote[0];
        var adjClose = result.Indicators.Adjclose?.FirstOrDefault();

        for (int i = 0; i < timestamps.Length; i++)
        {
            var date = DateTimeOffset.FromUnixTimeSeconds(timestamps[i]).UtcDateTime;

            var open = quote.Open?[i];
            var high = quote.High?[i];
            var low = quote.Low?[i];
            var close = quote.Close?[i];
            var volume = quote.Volume?[i];
            var adjustedClose = adjClose?.Adjclose?[i];

            if (!open.HasValue || !close.HasValue)
            {
                continue;
            }

            prices.Add(new StockPriceData
            {
                Symbol = symbol,
                Date = DateOnly.FromDateTime(date.Date),
                Open = (decimal)open.Value,
                High = (decimal)(high ?? open.Value),
                Low = (decimal)(low ?? open.Value),
                Close = (decimal)close.Value,
                AdjustedClose = (decimal)(adjustedClose ?? close.Value),
                Volume = volume ?? 0
            });
        }

        return prices;
    }
}

#region Internal DTOs for Yahoo Finance API

internal sealed class YahooChartResponse
{
    [JsonPropertyName("chart")]
    public YahooChart? Chart { get; set; }
}

internal sealed class YahooChart
{
    [JsonPropertyName("result")]
    public YahooChartResult[]? Result { get; set; }

    [JsonPropertyName("error")]
    public object? Error { get; set; }
}

internal sealed class YahooChartResult
{
    [JsonPropertyName("meta")]
    public YahooMeta? Meta { get; set; }

    [JsonPropertyName("timestamp")]
    public long[]? Timestamp { get; set; }

    [JsonPropertyName("indicators")]
    public YahooIndicators? Indicators { get; set; }
}

internal sealed class YahooMeta
{
    [JsonPropertyName("regularMarketPrice")]
    public decimal? RegularMarketPrice { get; set; }

    [JsonPropertyName("regularMarketVolume")]
    public long? RegularMarketVolume { get; set; }

    [JsonPropertyName("currency")]
    public string? Currency { get; set; }

    [JsonPropertyName("symbol")]
    public string? Symbol { get; set; }
}

internal sealed class YahooIndicators
{
    [JsonPropertyName("quote")]
    public YahooQuote[]? Quote { get; set; }

    [JsonPropertyName("adjclose")]
    public YahooAdjClose[]? Adjclose { get; set; }
}

internal sealed class YahooQuote
{
    [JsonPropertyName("open")]
    public double?[]? Open { get; set; }

    [JsonPropertyName("high")]
    public double?[]? High { get; set; }

    [JsonPropertyName("low")]
    public double?[]? Low { get; set; }

    [JsonPropertyName("close")]
    public double?[]? Close { get; set; }

    [JsonPropertyName("volume")]
    public long?[]? Volume { get; set; }
}

internal sealed class YahooAdjClose
{
    [JsonPropertyName("adjclose")]
    public double?[]? Adjclose { get; set; }
}

#endregion
