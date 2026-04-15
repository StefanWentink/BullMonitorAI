using BullMonitor.Mine.Abstractions.Interfaces;

namespace BullMonitor.Mine.Abstractions;

/// <summary>
/// Represents a single stock price data point (OHLCV)
/// </summary>
public class StockPriceData
{
    public required string Symbol { get; init; }
    public DateOnly Date { get; init; }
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
public record StockPriceResult : ProviderJsonResult, IProviderResultFactory<StockPriceResult>
{
    public List<StockPriceData> Prices { get; init; } = [];

    public static StockPriceResult CreateFailure(ProviderResult source) => new()
    {
        Symbol = source.Symbol,
        ProviderName = source.ProviderName,
        IsSuccess = false,
        IsNotFound = source.IsNotFound,
        ErrorMessage = source.ErrorMessage
    };
}
