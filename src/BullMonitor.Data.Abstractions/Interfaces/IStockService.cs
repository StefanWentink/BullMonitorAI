using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Models;

namespace BullMonitor.Data.Abstractions.Interfaces;

public interface IStockService
{
    Task<Stock?> GetBySymbol(string symbol, CancellationToken cancellationToken);
    Task<List<Stock>> GetAllActive(CancellationToken cancellationToken);
    Task<List<StockLatestPriceData>> GetAllActiveIncludingLatestPrice(CancellationToken cancellationToken);
    Task<StockLatestPriceData?> GetIncludingLatestPrice(string symbol, CancellationToken cancellationToken);
}
