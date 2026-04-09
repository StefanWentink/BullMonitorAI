using System.Diagnostics;
using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions.TipRanks;
using BullMonitor.Services.Stock.Extensions;
using BullMonitor.Services.Stock.Interfaces;
using BullMonitor.Services.Stock.Models;
using Microsoft.Extensions.Logging;

using StockEntity = BullMonitor.Data.Abstractions.Entities.Stock;

namespace BullMonitor.Services.Stock.Services;
/// <summary>
/// Imports historical and latest stock prices using the TipRanks price provider,
/// which returns OHLCV history from the stock-historical-prices payload endpoint.
/// </summary>
public sealed class StockPriceImportService(
    IExternalDataProvider<ProviderResult<TipRanksPriceData>> tipRanksPriceProvider,
    IStockService stockQuery,
    IEntityRepositoryService<StockPrice> stockPriceRepository,
    IProviderAvailabilityService availabilityService,
    IDateTimeProvider dateTimeProvider,
    SyncProgressService syncProgress,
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
            var stockIncludingLatestPrice = await stockQuery.GetIncludingLatestPrice(symbol, cancellationToken);

            if (stockIncludingLatestPrice is null)
            {
                logger.LogWarning("Stock {Symbol} not found in database", symbol);
                return StockImportResult.Failure($"Stock {symbol} not found");
            }

            var availability = await availabilityService
                .GetAvailability(stockIncludingLatestPrice.Stock.Id, tipRanksPriceProvider.ProviderName, cancellationToken);

            return await ImportHistoricalPricesCore(
                stockIncludingLatestPrice.Stock,
                stockIncludingLatestPrice.LatestPrice,
                startDate.Value,
                endDate.Value,
                availability,
                cancellationToken);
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
            var stockIncludingLatestPrice = await stockQuery.GetIncludingLatestPrice(symbol, cancellationToken);

            if (stockIncludingLatestPrice is null)
                return StockImportResult.Failure($"Stock {symbol} not found");

            var availability = await availabilityService
                .GetAvailability(stockIncludingLatestPrice.Stock.Id, tipRanksPriceProvider.ProviderName, cancellationToken);

            return await UpdateLatestPriceCore(
                stockIncludingLatestPrice.Stock,
                stockIncludingLatestPrice.LatestPrice,
                availability,
                cancellationToken);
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

        var stocksIncludingLatestPrice = await stockQuery.GetAllActiveIncludingLatestPrice(cancellationToken);

        var availabilities = await availabilityService.GetAllAvailabilities(tipRanksPriceProvider.ProviderName, cancellationToken);

        logger.LogInformation("Updating latest prices for {Count} active stocks", stocksIncludingLatestPrice.Count);

        syncProgress.Start("prices", stocksIncludingLatestPrice.Count);

        int imported = 0, updated = 0, failed = 0;

        foreach (var stockIncludingLatestPrice in stocksIncludingLatestPrice)
        {
            var availability = availabilities
                .GetValueOrDefault(stockIncludingLatestPrice.Stock.Id)
                    ?? new ProviderAvailabilityStatus
                    {
                        StockId = stockIncludingLatestPrice.Stock.Id,
                        Provider = tipRanksPriceProvider.ProviderName
                    };

            var result = await UpdateLatestPriceCore(
                stockIncludingLatestPrice.Stock,
                stockIncludingLatestPrice.LatestPrice,
                availability,
                cancellationToken);

            if (result.IsSuccess)
            {
                imported += result.ItemsImported;
                updated += result.ItemsUpdated;
            }
            else
            {
                failed++;
                logger.LogWarning("Failed to update price for {Symbol}: {Error}", stockIncludingLatestPrice.Stock.Symbol, result.ErrorMessage);
            }
            syncProgress.Tick("prices");
        }

        stopwatch.Stop();
        logger.LogInformation(
            "Price sync completed: {Imported} inserted, {Updated} updated, {Failed} failed in {Elapsed}",
            imported, updated, failed, stopwatch.Elapsed);
        syncProgress.Finish("prices", $"{imported} inserted, {updated} updated in {stopwatch.Elapsed.TotalSeconds:F1}s");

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

        var stocksIncludingLatestPrice = await stockQuery.GetAllActiveIncludingLatestPrice(cancellationToken);
        var availabilities = await availabilityService.GetAllAvailabilities(tipRanksPriceProvider.ProviderName, cancellationToken);

        logger.LogInformation(
            "Importing historical prices for {Count} active stocks ({Start:yyyy-MM-dd} → {End:yyyy-MM-dd})",
            stocksIncludingLatestPrice.Count, startDate.Value, endDate.Value);

        syncProgress.Start("historical", stocksIncludingLatestPrice.Count);

        int imported = 0, updated = 0, skipped = 0, failed = 0;

        foreach (var stockIncludingLatestPrice in stocksIncludingLatestPrice)
        {
            var availability = availabilities.GetValueOrDefault(stockIncludingLatestPrice.Stock.Id)
                ?? new ProviderAvailabilityStatus { StockId = stockIncludingLatestPrice.Stock.Id, Provider = tipRanksPriceProvider.ProviderName };

            var result = await ImportHistoricalPricesCore(
                stockIncludingLatestPrice.Stock,
                stockIncludingLatestPrice.LatestPrice,
                startDate.Value,
                endDate.Value,
                availability,
                cancellationToken);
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
                    stockIncludingLatestPrice.Stock.Symbol, result.ErrorMessage);
            }
            syncProgress.Tick("historical");
        }

        stopwatch.Stop();
        logger.LogInformation(
            "Historical price import completed: {Imported} inserted, {Updated} updated, {Skipped} skipped, {Failed} failed in {Elapsed}",
            imported, updated, skipped, failed, stopwatch.Elapsed);
        syncProgress.Finish("historical", $"{imported} inserted, {updated} updated, {skipped} skipped in {stopwatch.Elapsed.TotalSeconds:F1}s");

        return StockImportResult.Success(imported, skipped, updated, stopwatch.Elapsed);
    }

    // ── Private core helpers ──────────────────────────────────────────────────

    private async Task<StockImportResult> ImportHistoricalPricesCore(
        StockEntity stock,
        DateTime? latestStored,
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
                    stock.Symbol, tipRanksPriceProvider.ProviderName);
                return StockImportResult.Success(0, 1, 0, stopwatch.Elapsed);
            }

            if (latestStored is not null)
            {
                logger.LogDebug(
                    "Historical prices for {Symbol} are already up to date (latest: {Date:yyyy-MM-dd})",
                    stock.Symbol, latestStored);
                return StockImportResult.Success(0, 1, 0, stopwatch.Elapsed);
            }

            var effectiveStart = latestStored is not null
                ? latestStored.Value.AddDays(1)
                : startDate.Date;

            if (effectiveStart > endDate.Date)
            {
                logger.LogInformation(
                    "Prices for {Symbol} are already up to date (latest stored: {Date:yyyy-MM-dd})",
                    stock.Symbol, latestStored);
                return StockImportResult.Success(0, 0, 0, stopwatch.Elapsed);
            }

            logger.LogInformation(
                "Importing prices for {Symbol} from {Provider} ({Start:yyyy-MM-dd} → {End:yyyy-MM-dd})",
                stock.Symbol, tipRanksPriceProvider.ProviderName, effectiveStart, endDate);

            var snapshot = await tipRanksPriceProvider.GetSnapshot(stock.Symbol, cancellationToken);

            if (snapshot is null || !snapshot.IsSuccess)
            {
                if (snapshot?.IsNotFound is true)
                {
                    logger.LogWarning("Symbol {Symbol} not found at {Provider}", stock.Symbol, tipRanksPriceProvider.ProviderName);
                    await availabilityService.SetAvailability(availability, false, cancellationToken);
                    return StockImportResult.Failure($"Symbol {stock.Symbol} not found at {tipRanksPriceProvider.ProviderName}");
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
        DateTime? latestStored,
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
                    stock.Symbol, tipRanksPriceProvider.ProviderName);
                return StockImportResult.Success(0, 1, 0, stopwatch.Elapsed);
            }

            var lastTradingDay = dateTimeProvider.MostRecentWorkingDay.ToDateTime(TimeOnly.MinValue);

            if (latestStored is not null
                && latestStored >= lastTradingDay)
            {
                logger.LogDebug(
                    "Latest price for {Symbol} is already up to date (latest: {Date:yyyy-MM-dd})",
                    stock.Symbol, latestStored);
                return StockImportResult.Success(0, 1, 0, stopwatch.Elapsed);
            }

            logger.LogInformation("Updating latest price for {Symbol}", stock.Symbol);

            var snapshot = await tipRanksPriceProvider.GetSnapshot(stock.Symbol, cancellationToken);

            if (snapshot?.IsSuccess != true || snapshot?.Result?.PriceHistory is null)
            {
                logger.LogDebug("Price for {Symbol} is not found", stock.Symbol);
                return StockImportResult.Success(0, 1, 0, stopwatch.Elapsed);
            }

            var priceData = latestStored is null
                ? snapshot?.Result?.PriceHistory.ToList()
                : snapshot?.Result?.PriceHistory.Where(x => x.Date > latestStored).ToList();

            if (priceData is null || priceData.Count == 0)
                return StockImportResult.Failure($"No price data available for {stock.Symbol}");

            var prices = priceData
                .Select(p => p.ToStockPriceEntity(stock.Id))
                .ToList();

            await stockPriceRepository.Insert(prices, cancellationToken);
            return StockImportResult.Success(prices.Count, 0, 0, stopwatch.Elapsed);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error updating latest price for {Symbol}", stock.Symbol);
            return StockImportResult.Failure(ex.Message);
        }
    }
}
