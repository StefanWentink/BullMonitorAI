using BullMonitor.Services.Stock.Models;

namespace BullMonitor.Services.Stock.Interfaces;

/// <summary>
/// Service for importing stock ratings from external providers
/// </summary>
public interface IRatingImportService
{
    Task<StockImportResult> ImportRatings(
        string symbol,
        DateTime? startDate,
        CancellationToken cancellationToken);
}
