using System.Diagnostics;
using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions.TipRanks;
using BullMonitor.Mine.Abstractions.YahooFinance;
using BullMonitor.Services.Stock.Configuration;
using BullMonitor.Services.Stock.Extensions;
using BullMonitor.Services.Stock.Interfaces;
using BullMonitor.Services.Stock.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using StockEntity = BullMonitor.Data.Abstractions.Entities.Stock;

namespace BullMonitor.Services.Stock.Services;
/// <summary>
/// Imports historical and latest stock prices using the TipRanks price provider,
/// which returns OHLCV history from the stock-historical-prices payload endpoint.
/// </summary>
public sealed class StockPriceImportService(
    IExternalDataProvider<ProviderResult<TipRanksPriceData>> tipRanksPriceProvider,
    IExternalDataProvider<ProviderResult<YahooFinanceData>> yahooPriceProvider,
    IOptions<PriceImportOptions> options,
    IStockService stockQuery,
    IEntityRepositoryService<StockPrice> stockPriceRepository,
    IProviderAvailabilityService availabilityService,
    IDateTimeProvider dateTimeProvider,
    SyncProgressService syncProgress,
    ILogger<StockPriceImportService> logger) : IPriceImportService
{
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

    private async Task<StockImportResult> UpdateLatestPriceCore(
        StockEntity stock,
        DateTime? latestStored,
        ProviderAvailabilityStatus availability,
        CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();

        var lastTradingDay = dateTimeProvider.MostRecentWorkingDay.ToDateTime(TimeOnly.MinValue);

        if (latestStored is not null && latestStored >= lastTradingDay)
        {
            logger.LogDebug(
                "Latest price for {Symbol} is already up to date (latest: {Date:yyyy-MM-dd})",
                stock.Symbol, latestStored);
            return StockImportResult.Success(0, 1, 0, stopwatch.Elapsed);
        }

        return await UpdateLatestPriceTipRanks(
            stock,
            lastTradingDay,
            availability,
            cancellationToken);
    }


    private async Task<StockImportResult> UpdateLatestPriceTipRanks(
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
                    "Skipping latest price update for {Symbol} — {Provider} has marked it as unavailable, falling back to {Fallback}",
                    stock.Symbol, tipRanksPriceProvider.ProviderName, yahooPriceProvider.ProviderName);

                var yahooAvailability = await availabilityService
                    .GetAvailability(stock.Id, yahooPriceProvider.ProviderName, cancellationToken);

                return await UpdateLatestPricesYahoo(
                    stock,
                    latestStored,
                    yahooAvailability,
                    cancellationToken);
            }

            logger.LogInformation("Updating latest price for {Symbol}", stock.Symbol);

            var snapshot = await tipRanksPriceProvider.GetSnapshot(stock.Symbol, cancellationToken);

            if (snapshot?.IsNotFound is true)
            {
                logger.LogWarning(
                    "Symbol {Symbol} not found at {Provider}, falling back to {Fallback}",
                    stock.Symbol, tipRanksPriceProvider.ProviderName, yahooPriceProvider.ProviderName);

                await availabilityService
                    .SetAvailability(availability, false, cancellationToken);

                var priceBackupYahoo = options.Value.EnableYahooFallback;

                if (!priceBackupYahoo)
                {
                    return StockImportResult.Success(0, 1, 0, stopwatch.Elapsed);
                }

                var yahooAvailability = await availabilityService
                    .GetAvailability(stock.Id, yahooPriceProvider.ProviderName, cancellationToken);

                return await UpdateLatestPricesYahoo(
                    stock,
                    latestStored,
                    yahooAvailability,
                    cancellationToken);
            }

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

    private async Task<StockImportResult> UpdateLatestPricesYahoo(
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
                    stock.Symbol, yahooPriceProvider.ProviderName);

                return StockImportResult.Success(0, 1, 0, stopwatch.Elapsed);
            }

            logger.LogInformation("Updating latest price for {Symbol}", stock.Symbol);

            var snapshot = await yahooPriceProvider.GetSnapshot(stock.Symbol, cancellationToken);

            if (snapshot?.IsNotFound is true)
            {
                logger.LogWarning(
                    "Symbol {Symbol} not found at {Provider}.",
                    stock.Symbol, yahooPriceProvider.ProviderName);

                await availabilityService.SetAvailability(availability, false, cancellationToken);

                return StockImportResult.Success(0, 1, 0, stopwatch.Elapsed);
            }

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
