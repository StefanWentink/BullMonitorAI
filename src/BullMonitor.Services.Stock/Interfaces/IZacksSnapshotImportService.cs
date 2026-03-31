using BullMonitor.Services.Stock.Models;

namespace BullMonitor.Services.Stock.Interfaces;

public interface IZacksSnapshotImportService
{
    /// <summary>Sync today's Zacks snapshot for all active stocks.</summary>
    Task<StockImportResult> SyncAll(CancellationToken cancellationToken);

    /// <summary>Sync today's Zacks snapshot for a single stock symbol.</summary>
    Task<StockImportResult> Sync(string symbol, CancellationToken cancellationToken);
}
