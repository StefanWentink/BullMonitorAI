using BullMonitor.Services.Stock.Models;

namespace BullMonitor.Services.Stock.Interfaces;

public interface IFinvizSnapshotImportService
{
    Task<StockImportResult> SyncAll(CancellationToken cancellationToken);
    Task<StockImportResult> Sync(string symbol, CancellationToken cancellationToken);
}
