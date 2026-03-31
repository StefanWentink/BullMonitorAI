using BullMonitor.Services.Stock.Models;

namespace BullMonitor.Services.Stock.Interfaces;

/// <summary>
/// Service for importing and managing stock data from external providers
/// </summary>
public interface IStockImportService
{
    /// <summary>
    /// Imports historical stock prices for a given symbol
    /// </summary>
    Task<StockImportResult> ImportHistoricalPrices(
        string symbol,
        DateTime? startDate,
        DateTime? endDate,
        CancellationToken cancellationToken);

    /// <summary>
    /// Updates latest stock price for a given symbol
    /// </summary>
    Task<StockImportResult> UpdateLatestPrice(
        string symbol,
        CancellationToken cancellationToken);

    /// <summary>
    /// Imports historical ratings for a given symbol
    /// </summary>
    Task<StockImportResult> ImportRatings(
        string symbol,
        DateTime? startDate,
        CancellationToken cancellationToken);

    /// <summary>
    /// Imports stock metadata and ensures it exists in database
    /// </summary>
    Task<StockImportResult> ImportStockMetadata(
        string symbol,
        CancellationToken cancellationToken);
}
