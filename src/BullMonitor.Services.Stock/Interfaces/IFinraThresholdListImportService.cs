using BullMonitor.Services.Stock.Models;

namespace BullMonitor.Services.Stock.Interfaces;

public interface IFinraThresholdListImportService
{
    /// <summary>
    /// Downloads all new FINRA <c>thresholdList</c> records since the latest trade date already
    /// stored in the database (default: 2025-01-01 when the table is empty), matches them against
    /// the active stock universe and inserts any records not yet present.
    /// </summary>
    Task<StockImportResult> SyncAll(CancellationToken cancellationToken);
}
