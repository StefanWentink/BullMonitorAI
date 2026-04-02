namespace BullMonitor.Mine.Abstractions.Interfaces;

/// <summary>
/// Provides stock lists from external data sources
/// </summary>
public interface IStockListProvider
{
    /// <summary>
    /// Returns all stocks matching any of the provided exchange codes.
    /// Implementations may fetch and cache globally, filtering client-side.
    /// </summary>
    Task<List<StockListInfo>> GetStocks(
        IReadOnlyCollection<string> exchangeCodes,
        CancellationToken cancellationToken);
}

/// <summary>
/// Basic stock information from stock list APIs
/// </summary>
public sealed class StockListInfo
{
    public required string Symbol { get; init; }
    public required string Name { get; init; }
    public string? Exchange { get; init; }
    public string? ExchangeShortName { get; init; }
    public decimal? Price { get; init; }
    public string? Type { get; init; }
    public string? Sector { get; init; }
    public string? Industry { get; init; }
}
