using BullMonitor.Services.Stock.Models;

namespace BullMonitor.Services.Stock.Interfaces;

/// <summary>
/// Service for importing stock prices from external providers
/// </summary>
public interface IPriceImportService
{
    Task<StockImportResult> UpdateLatestPrice(
        string symbol,
        CancellationToken cancellationToken);

    Task<StockImportResult> UpdateAllLatestPrices(
        CancellationToken cancellationToken);
}
