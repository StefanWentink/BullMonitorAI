using BullMonitor.Services.Stock.Models;

namespace BullMonitor.Services.Stock.Interfaces;

public interface IFinraShortVolumeDailyImportService
{
    /// <summary>
    /// Downloads the rolling 6-month <c>regShoDaily</c> short-volume records for every
    /// active stock, aggregates per-venue rows into one entry per trade date, and inserts
    /// only the dates not already stored.
    /// </summary>
    Task<StockImportResult> SyncAll(CancellationToken cancellationToken);
}
