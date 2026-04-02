using BullMonitor.Services.Stock.Interfaces;
using BullMonitor.Services.Stock.Models;
using Microsoft.Extensions.Logging;

namespace BullMonitor.Services.Stock.Services;

/// <summary>
/// Orchestrates complete stock data import (metadata and prices).
/// Per-provider rating imports are handled by their dedicated import services.
/// </summary>
public sealed class StockImportService(
    IPriceImportService priceImportService,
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

    public Task<StockImportResult> ImportStockMetadata(
        string symbol,
        CancellationToken cancellationToken)
        => throw new NotImplementedException(
            $"{nameof(ImportStockMetadata)} is not yet implemented.");
}
