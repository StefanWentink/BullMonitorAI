using System.Text.Json.Serialization;

namespace BullMonitor.Mine.Polygon.Dtos;

/// <summary>
/// Response from Polygon.io <c>/v2/aggs/grouped/locale/us/market/stocks/{date}</c>.
/// Contains OHLCV bars for every US ticker on the given date.
/// </summary>
internal sealed class PolygonGroupedDailyResponse
{
    [JsonPropertyName("status")]
    public string? Status { get; set; }

    [JsonPropertyName("queryCount")]
    public int? QueryCount { get; set; }

    [JsonPropertyName("resultsCount")]
    public int? ResultsCount { get; set; }

    [JsonPropertyName("results")]
    public List<PolygonAggBar>? Results { get; set; }
}

/// <summary>
/// A single OHLCV bar from Polygon.io aggregates.
/// </summary>
internal sealed class PolygonAggBar
{
    /// <summary>Ticker symbol (uppercase).</summary>
    [JsonPropertyName("T")]
    public string? Ticker { get; set; }

    /// <summary>Open price.</summary>
    [JsonPropertyName("o")]
    public double Open { get; set; }

    /// <summary>High price.</summary>
    [JsonPropertyName("h")]
    public double High { get; set; }

    /// <summary>Low price.</summary>
    [JsonPropertyName("l")]
    public double Low { get; set; }

    /// <summary>Close price.</summary>
    [JsonPropertyName("c")]
    public double Close { get; set; }

    /// <summary>Volume.</summary>
    [JsonPropertyName("v")]
    public double Volume { get; set; }

    /// <summary>Volume-weighted average price.</summary>
    [JsonPropertyName("vw")]
    public double? Vwap { get; set; }

    /// <summary>Unix timestamp in milliseconds for the start of the aggregate window.</summary>
    [JsonPropertyName("t")]
    public long Timestamp { get; set; }

    /// <summary>Number of transactions in the aggregate window.</summary>
    [JsonPropertyName("n")]
    public int? NumberOfTransactions { get; set; }
}
