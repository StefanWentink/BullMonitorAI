using BullMonitor.Services.Stock.Models;

namespace BullMonitor.Services.Stock.Interfaces;

public interface IEdgarFundamentalsImportService
{
    Task<StockImportResult> SyncAll(CancellationToken cancellationToken);
    Task<StockImportResult> Sync(string symbol, CancellationToken cancellationToken);
}
