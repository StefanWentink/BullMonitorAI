namespace BullMonitor.Mine.Abstractions;

/// <summary>
/// Represents a single stock price data point (OHLCV)
/// </summary>
public class StockPriceData
{
    public required string Symbol { get; init; }
    public DateTime Date { get; init; }
    public decimal Open { get; init; }
    public decimal High { get; init; }
    public decimal Low { get; init; }
    public decimal Close { get; init; }
    public decimal AdjustedClose { get; init; }
    public long Volume { get; init; }
}

/// <summary>
/// Result wrapper for stock price queries
/// </summary>
public class StockPriceResult : ProviderResult
{
    public List<StockPriceData> Prices { get; init; } = [];
}
