using BullMonitor.Services.Stock.Models;

namespace BullMonitor.Services.Stock.Interfaces;

public interface ISectorIndustrySyncService
{
    /// <summary>
    /// For every active stock currently assigned to an UNKNOWN industry, fetches the
    /// TipRanks company sector and industry, resolves or creates the matching entities,
    /// and updates the stock's <c>IndustryId</c>.
    /// </summary>
    Task<StockImportResult> SyncAsync(CancellationToken cancellationToken);
}
