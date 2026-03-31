using BullMonitor.Data.Abstractions.Entities;

namespace BullMonitor.Data.Abstractions.Interfaces;

public interface IStockPriceQuery
{
    Task<StockPrice?> GetLatestForStock(int stockId, CancellationToken cancellationToken);
    Task<StockPrice?> GetForStockOnDate(int stockId, DateTime date, CancellationToken cancellationToken);
}
