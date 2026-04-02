namespace BullMonitor.Mine.Abstractions.Interfaces;

/// <summary>
/// Interface for fetching stock price data from external sources
/// </summary>
public interface IStockPriceProvider : IExternalDataProvider
{
    Task<StockPriceResult> GetHistoricalPrices(
        string symbol,
        DateTime startDate,
        DateTime endDate,
        CancellationToken cancellationToken);

    Task<StockPriceData?> GetLatestPrice(
        string symbol,
        CancellationToken cancellationToken);
}
