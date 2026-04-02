using System.Diagnostics;
using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions.YahooFinance;
using BullMonitor.Services.Stock.Extensions;
using BullMonitor.Services.Stock.Interfaces;
using BullMonitor.Services.Stock.Models;
using Microsoft.Extensions.Logging;

namespace BullMonitor.Services.Stock.Services;

using StockEntity = BullMonitor.Data.Abstractions.Entities.Stock;

/// <summary>
/// Imports historical and latest stock prices using the Yahoo Finance provider,
/// which returns up to 5 years of OHLCV data via its chart endpoint.
/// </summary>
public sealed class StockPriceImportService(
    IExternalDataProvider<ProviderResult<YahooFinanceData>> priceProvider,
    IStockService stockQuery,
    IStockPriceService stockPriceQuery,
    IEntityRepositoryService<StockPrice> stockPriceRepository,
    IProviderAvailabilityService availabilityService,
    IDateTimeProvider dateTimeProvider,
    ILogger<StockPriceImportService> logger) : IPriceImportService
{
    public async Task<StockImportResult> ImportHistoricalPrices(
        string symbol,
        DateTime? startDate,
        DateTime? endDate,
        CancellationToken cancellationToken)
    {
        startDate ??= dateTimeProvider.UtcNow.UtcDateTime.AddYears(-5);
        endDate ??= dateTimeProvider.UtcNow.UtcDateTime;

        try
        {
            var stock = await stockQuery.GetBySymbol(symbol, cancellationToken);
            if (stock is null)
            {
                logger.LogWarning("Stock {Symbol} not found in database", symbol);
                return StockImportResult.Failure($"Stock {symbol} not found");
            }

            var availability = await availabilityService
                .GetAvailability(stock.Id, priceProvider.ProviderName, cancellationToken);

            return await ImportHistoricalPricesCore(stock, startDate.Value, endDate.Value, availability, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error importing prices for {Symbol}", symbol);
            return StockImportResult.Failure(ex.Message);
        }
    }

    public async Task<StockImportResult> UpdateLatestPrice(
        string symbol,
        CancellationToken cancellationToken)
    {
        try
        {
            var stock = await stockQuery.GetBySymbol(symbol, cancellationToken);
            if (stock is null)
                return StockImportResult.Failure($"Stock {symbol} not found");

            var availability = await availabilityService
                .GetAvailability(stock.Id, priceProvider.ProviderName, cancellationToken);

            return await UpdateLatestPriceCore(stock, availability, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error updating latest price for {Symbol}", symbol);
            return StockImportResult.Failure(ex.Message);
        }
    }

    public async Task<StockImportResult> UpdateAllLatestPrices(CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();

        var stocks = await stockQuery.GetAllActive(cancellationToken);
        var availabilities = await availabilityService.GetAllAvailabilities(priceProvider.ProviderName, cancellationToken);
        logger.LogInformation("Updating latest prices for {Count} active stocks", stocks.Count);

        int imported = 0, updated = 0, failed = 0;

        foreach (var stock in stocks)
        {
            var availability = availabilities.GetValueOrDefault(stock.Id)
                ?? new ProviderAvailabilityStatus { StockId = stock.Id, Provider = priceProvider.ProviderName };

            var result = await UpdateLatestPriceCore(stock, availability, cancellationToken);

            if (result.IsSuccess)
            {
                imported += result.ItemsImported;
                updated += result.ItemsUpdated;
            }
            else
            {
                failed++;
                logger.LogWarning("Failed to update price for {Symbol}: {Error}", stock.Symbol, result.ErrorMessage);
            }
        }

        stopwatch.Stop();
        logger.LogInformation(
            "Price sync completed: {Imported} inserted, {Updated} updated, {Failed} failed in {Elapsed}",
            imported, updated, failed, stopwatch.Elapsed);

        return StockImportResult.Success(imported, 0, updated, stopwatch.Elapsed);
    }

    public async Task<StockImportResult> ImportAllHistoricalPrices(
        DateTime? startDate,
        DateTime? endDate,
        CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        startDate ??= dateTimeProvider.UtcNow.UtcDateTime.AddYears(-5);
        endDate ??= dateTimeProvider.UtcNow.UtcDateTime;

        var stocks = await stockQuery.GetAllActive(cancellationToken);
        var availabilities = await availabilityService.GetAllAvailabilities(priceProvider.ProviderName, cancellationToken);
        logger.LogInformation(
            "Importing historical prices for {Count} active stocks ({Start:yyyy-MM-dd} → {End:yyyy-MM-dd})",
            stocks.Count, startDate.Value, endDate.Value);

        int imported = 0, updated = 0, skipped = 0, failed = 0;

        foreach (var stock in stocks)
        {
            var availability = availabilities.GetValueOrDefault(stock.Id)
                ?? new ProviderAvailabilityStatus { StockId = stock.Id, Provider = priceProvider.ProviderName };

            var result = await ImportHistoricalPricesCore(stock, startDate.Value, endDate.Value, availability, cancellationToken);
            if (result.IsSuccess)
            {
                imported += result.ItemsImported;
                updated += result.ItemsUpdated;
                skipped += result.ItemsSkipped;
            }
            else
            {
                failed++;
                logger.LogWarning(
                    "Failed to import historical prices for {Symbol}: {Error}",
                    stock.Symbol, result.ErrorMessage);
            }
        }

        stopwatch.Stop();
        logger.LogInformation(
            "Historical price import completed: {Imported} inserted, {Updated} updated, {Skipped} skipped, {Failed} failed in {Elapsed}",
            imported, updated, skipped, failed, stopwatch.Elapsed);

        return StockImportResult.Success(imported, skipped, updated, stopwatch.Elapsed);
    }

    // ── Private core helpers ──────────────────────────────────────────────────

    private async Task<StockImportResult> ImportHistoricalPricesCore(
        StockEntity stock,
        DateTime startDate,
        DateTime endDate,
        ProviderAvailabilityStatus availability,
        CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();

        try
        {
            if (!availability.IsKnown)
            {
                logger.LogDebug(
                    "Skipping historical price import for {Symbol} — {Provider} has marked it as unavailable",
                    stock.Symbol, priceProvider.ProviderName);
                return StockImportResult.Success(0, 1, 0, stopwatch.Elapsed);
            }

            var latestStored = await stockPriceQuery.GetLatestForStock(stock.Id, cancellationToken);
            if (latestStored is not null)
            {
                logger.LogDebug(
                    "Historical prices for {Symbol} are already up to date (latest: {Date:yyyy-MM-dd})",
                    stock.Symbol, latestStored.Date);
                return StockImportResult.Success(0, 1, 0, stopwatch.Elapsed);
            }

            var effectiveStart = latestStored is not null
                ? latestStored.Date.AddDays(1)
                : startDate.Date;

            if (effectiveStart > endDate.Date)
            {
                logger.LogInformation(
                    "Prices for {Symbol} are already up to date (latest stored: {Date:yyyy-MM-dd})",
                    stock.Symbol, latestStored!.Date);
                return StockImportResult.Success(0, 0, 0, stopwatch.Elapsed);
            }

            logger.LogInformation(
                "Importing prices for {Symbol} from {Provider} ({Start:yyyy-MM-dd} → {End:yyyy-MM-dd})",
                stock.Symbol, priceProvider.ProviderName, effectiveStart, endDate);

            var snapshot = await priceProvider.GetSnapshot(stock.Symbol, cancellationToken);

            if (snapshot is null || !snapshot.IsSuccess)
            {
                if (snapshot?.IsNotFound is true)
                {
                    logger.LogWarning("Symbol {Symbol} not found at {Provider}", stock.Symbol, priceProvider.ProviderName);
                    await availabilityService.SetAvailability(availability, false, cancellationToken);
                    return StockImportResult.Failure($"Symbol {stock.Symbol} not found at {priceProvider.ProviderName}");
                }

                logger.LogWarning("Failed to fetch prices for {Symbol}: {Error}", stock.Symbol, snapshot?.ErrorMessage);
                return StockImportResult.Failure(snapshot?.ErrorMessage ?? "Unknown error");
            }

            await availabilityService.SetAvailability(availability, true, cancellationToken);

            var cutoff = latestStored?.Date ?? DateTime.MinValue;
            var newPrices = snapshot.Result!.PriceHistory
                .Where(p => p.Date.Date > cutoff && p.Date.Date >= effectiveStart && p.Date.Date <= endDate.Date)
                .ToList();

            if (newPrices.Count == 0)
            {
                logger.LogInformation("No new prices found for {Symbol}", stock.Symbol);
                return StockImportResult.Success(0, 0, 0, stopwatch.Elapsed);
            }

            var entities = newPrices.Select(p => p.ToStockPriceEntity(stock.Id)).ToList();
            await stockPriceRepository.Insert(entities, cancellationToken);

            logger.LogInformation("Price import complete for {Symbol}: {Imported} inserted", stock.Symbol, entities.Count);
            return StockImportResult.Success(entities.Count, 0, 0, stopwatch.Elapsed);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error importing prices for {Symbol}", stock.Symbol);
            return StockImportResult.Failure(ex.Message);
        }
    }

    private async Task<StockImportResult> UpdateLatestPriceCore(
        StockEntity stock,
        ProviderAvailabilityStatus availability,
        CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        try
        {
            if (!availability.IsKnown)
            {
                logger.LogDebug(
                    "Skipping latest price update for {Symbol} — {Provider} has marked it as unavailable",
                    stock.Symbol, priceProvider.ProviderName);
                return StockImportResult.Success(0, 1, 0, stopwatch.Elapsed);
            }

            var lastTradingDay = dateTimeProvider.MostRecentWorkingDay;
            var latestStored = await stockPriceQuery.GetLatestForStock(stock.Id, cancellationToken);

            if (latestStored is not null
                && latestStored.Date.Date >= lastTradingDay.ToDateTime(TimeOnly.MinValue))
            {
                logger.LogDebug(
                    "Latest price for {Symbol} is already up to date (latest: {Date:yyyy-MM-dd})",
                    stock.Symbol, latestStored.Date);
                return StockImportResult.Success(0, 1, 0, stopwatch.Elapsed);
            }

            logger.LogInformation("Updating latest price for {Symbol}", stock.Symbol);

            var snapshot = await priceProvider.GetSnapshot(stock.Symbol, cancellationToken);
            var priceData = snapshot?.Result?.LatestPrice;

            if (priceData is null)
                return StockImportResult.Failure($"No price data available for {stock.Symbol}");

            var today = priceData.Date.Date;
            var existingPrice = await stockPriceQuery.GetForStockOnDate(stock.Id, today, cancellationToken);

            if (existingPrice is null)
            {
                await stockPriceRepository.Insert(priceData.ToStockPriceEntity(stock.Id), cancellationToken);
                return StockImportResult.Success(1, 0, 0, stopwatch.Elapsed);
            }

            existingPrice.Open = priceData.Open;
            existingPrice.High = priceData.High;
            existingPrice.Low = priceData.Low;
            existingPrice.Close = priceData.Close;
            existingPrice.AdjustedClose = priceData.AdjustedClose;
            existingPrice.Volume = priceData.Volume;

            await stockPriceRepository.Update(existingPrice, cancellationToken);
            return StockImportResult.Success(0, 0, 1, stopwatch.Elapsed);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error updating latest price for {Symbol}", stock.Symbol);
            return StockImportResult.Failure(ex.Message);
        }
    }
}
