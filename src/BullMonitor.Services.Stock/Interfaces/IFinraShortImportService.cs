using BullMonitor.Services.Stock.Models;

namespace BullMonitor.Services.Stock.Interfaces;

public interface IFinraShortImportService
{
    /// <summary>
    /// Downloads new FINRA <c>consolidatedShortInterest</c> and <c>regShoDaily</c> records
    /// for every active stock, storing only dates not already in the database.
    /// The request is built per-stock: datasets that are already fresh are skipped.
    /// </summary>
    Task<StockImportResult> SyncAll(CancellationToken cancellationToken);
}
