using BullMonitor.Data.Abstractions.Models;

namespace BullMonitor.Data.Abstractions.Interfaces;

public interface IStockQuery
{
    Task<List<StockLatestPriceData>> GetAllActiveIncludingLatestPrice(
        CancellationToken cancellationToken);

    Task<StockLatestPriceData?> GetIncludingLatestPrice(
        string symbol,
        CancellationToken cancellationToken);
}
