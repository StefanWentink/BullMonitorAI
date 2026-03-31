using BullMonitor.Services.Stock.Interfaces;
using BullMonitor.Services.Stock.Models;
using Microsoft.Extensions.Logging;

namespace BullMonitor.Services.Stock.Services;

/// <summary>
/// Orchestrates complete stock data import (metadata, prices, and ratings)
/// Follows Dependency Inversion Principle - depends on abstractions (interfaces) not implementations
/// </summary>
public sealed class StockImportService(
    IPriceImportService priceImportService,
    IRatingImportService ratingImportService,
    ILogger<StockImportService> logger) : IStockImportService
{

    public async Task<StockImportResult> ImportHistoricalPrices(
        string symbol,
        DateTime? startDate,
        DateTime? endDate,
        CancellationToken cancellationToken)
    {
        return await priceImportService.ImportHistoricalPrices(
            symbol, startDate, endDate, cancellationToken);
    }

    public async Task<StockImportResult> UpdateLatestPrice(
        string symbol,
        CancellationToken cancellationToken)
    {
        return await priceImportService.UpdateLatestPrice(symbol, cancellationToken);
    }

    public async Task<StockImportResult> ImportRatings(
        string symbol,
        DateTime? startDate,
        CancellationToken cancellationToken)
    {
        return await ratingImportService.ImportRatings(symbol, startDate, cancellationToken);
    }

    public Task<StockImportResult> ImportStockMetadata(
        string symbol,
        CancellationToken cancellationToken)
        => throw new NotImplementedException(
            $"{nameof(ImportStockMetadata)} is not yet implemented.");

    /// <summary>
    /// Imports complete stock data: metadata + historical prices + ratings
    /// </summary>
    public async Task<StockImportResult> ImportCompleteStockData(
        string symbol,
        DateTime? startDate,
        DateTime? endDate,
        CancellationToken cancellationToken)
    {
        logger.LogInformation("Starting complete data import for {Symbol}", symbol);

        var totalImported = 0;
        var totalSkipped = 0;
        var totalUpdated = 0;
        var errors = new List<string>();

        // 1. Import historical prices
        var pricesResult = await ImportHistoricalPrices(symbol, startDate, endDate, cancellationToken);
        if (pricesResult.IsSuccess)
        {
            totalImported += pricesResult.ItemsImported;
            totalSkipped += pricesResult.ItemsSkipped;
            totalUpdated += pricesResult.ItemsUpdated;
        }
        else
        {
            errors.Add($"Prices: {pricesResult.ErrorMessage}");
        }

        // 3. Import ratings
        var ratingsResult = await ImportRatings(symbol, startDate, cancellationToken);
        if (ratingsResult.IsSuccess)
        {
            totalImported += ratingsResult.ItemsImported;
            totalSkipped += ratingsResult.ItemsSkipped;
            totalUpdated += ratingsResult.ItemsUpdated;
        }
        else
        {
            errors.Add($"Ratings: {ratingsResult.ErrorMessage}");
        }

        if (errors.Count > 0)
        {
            logger.LogWarning("Complete import for {Symbol} had errors: {Errors}",
                symbol, string.Join("; ", errors));
            return StockImportResult.Failure(string.Join("; ", errors));
        }

        logger.LogInformation("Complete import for {Symbol} finished: {Imported} imported, {Updated} updated, {Skipped} skipped",
            symbol, totalImported, totalUpdated, totalSkipped);

        return StockImportResult.Success(totalImported, totalSkipped, totalUpdated);
    }
}
