using BullMonitor.Data.Abstractions.Entities;

namespace BullMonitor.Data.Abstractions.Interfaces;

public interface IStockPriceService
{
    Task<StockPrice?> GetLatestForStock(int stockId, CancellationToken cancellationToken);
    Task<StockPrice?> GetForStockOnDate(int stockId, DateOnly date, CancellationToken cancellationToken);
}
