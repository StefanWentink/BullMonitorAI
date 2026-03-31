using BullMonitor.Services.Stock.Models;

namespace BullMonitor.Services.Stock.Interfaces;

/// <summary>
/// Service for importing stock prices from external providers
/// </summary>
public interface IPriceImportService
{
    Task<StockImportResult> ImportHistoricalPrices(
        string symbol,
        DateTime? startDate,
        DateTime? endDate,
        CancellationToken cancellationToken);

    Task<StockImportResult> UpdateLatestPrice(
        string symbol,
        CancellationToken cancellationToken);

    Task<StockImportResult> UpdateAllLatestPrices(
        CancellationToken cancellationToken);

    Task<StockImportResult> ImportAllHistoricalPrices(
        DateTime? startDate,
        DateTime? endDate,
        CancellationToken cancellationToken);
}
