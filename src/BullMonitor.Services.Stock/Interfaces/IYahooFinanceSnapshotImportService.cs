using BullMonitor.Services.Stock.Models;

namespace BullMonitor.Services.Stock.Interfaces;

public interface IYahooFinanceSnapshotImportService
{
    /// <summary>Sync today's Yahoo Finance snapshot for all active stocks.</summary>
    Task<StockImportResult> SyncAll(CancellationToken cancellationToken);

    /// <summary>Sync today's Yahoo Finance snapshot for a single stock symbol.</summary>
    Task<StockImportResult> Sync(string symbol, CancellationToken cancellationToken);
}
