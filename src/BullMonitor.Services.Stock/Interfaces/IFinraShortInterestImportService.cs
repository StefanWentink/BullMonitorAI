using BullMonitor.Services.Stock.Models;

namespace BullMonitor.Services.Stock.Interfaces;

public interface IFinraShortInterestImportService
{
    /// <summary>
    /// Downloads all new FINRA records since the last stored dates and stores them
    /// for every stock in our active universe. Covers two datasets in one call:
    /// <c>consolidatedShortInterest</c> (biweekly) and <c>thresholdList</c> (daily).
    /// </summary>
    Task<StockImportResult> SyncAll(CancellationToken cancellationToken);
}
