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
/// Fetches missing daily prices for all active stocks.
/// Primary provider: TipRanks (stock-historical-prices endpoint).
/// Fallback: Yahoo Finance — activated when TipRanks marks a symbol as unavailable,
/// or when the symbol is not found and <c>PriceImport.EnableYahooFallback</c> is true.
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
            var availability = availabilities.GetValueOrDefault(stockIncludingLatestPrice.Stock.Id)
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

    // ── Core orchestration ────────────────────────────────────────────────────────

    private async Task<StockImportResult> UpdateLatestPriceCore(
        StockEntity stock,
        DateTime? latestStored,
        ProviderAvailabilityStatus tipRanksAvailability,
        CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();

        var lastTradingDay = dateTimeProvider.MostRecentWorkingDay.ToDateTime(TimeOnly.MinValue);

        if (latestStored is not null && latestStored >= lastTradingDay)
        {
            logger.LogDebug(
                "Price for {Symbol} already up to date ({Date:yyyy-MM-dd})",
                stock.Symbol, latestStored);
            return StockImportResult.Success(0, 1, 0, stopwatch.Elapsed);
        }

        try
        {
            // ── Primary: TipRanks ──────────────────────────────────────────────────
            if (tipRanksAvailability.IsKnown)
            {
                var (tipResult, tipNotFound) = await FetchAndInsertPrices(
                    stock, lastTradingDay, tipRanksAvailability,
                    tipRanksPriceProvider, d => d.PriceHistory,
                    stopwatch, cancellationToken);

                if (!tipNotFound) return tipResult;

                // Symbol unknown to TipRanks — fall through to Yahoo only when allowed.
                if (!options.Value.EnableYahooFallback)
                    return StockImportResult.Success(0, 1, 0, stopwatch.Elapsed);
            }
            else
            {
                logger.LogDebug(
                    "{Symbol} unavailable on {Provider}, trying {Fallback}",
                    stock.Symbol, tipRanksPriceProvider.ProviderName, yahooPriceProvider.ProviderName);
            }

            // Symbol unknown to TipRanks — fall through to Yahoo only when allowed.
            if (!options.Value.EnableYahooFallback)
                return StockImportResult.Success(0, 1, 0, stopwatch.Elapsed);

            // ── Fallback: Yahoo Finance ────────────────────────────────────────────
            var yahooAvailability = await availabilityService
                .GetAvailability(stock.Id, yahooPriceProvider.ProviderName, cancellationToken);

            var (yahooResult, _) = await FetchAndInsertPrices(
                stock, lastTradingDay, yahooAvailability,
                yahooPriceProvider, d => d.PriceHistory,
                stopwatch, cancellationToken);

            return yahooResult;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error updating price for {Symbol}", stock.Symbol);
            return StockImportResult.Failure(ex.Message);
        }
    }

    // ── Provider-agnostic fetch helper ────────────────────────────────────────────

    /// <summary>
    /// Availability-aware fetch-and-insert loop shared by all price providers.
    /// Returns <c>isProviderNotFound = true</c> when the symbol is unknown to this
    /// provider so the caller can decide whether to invoke a fallback.
    /// </summary>
    private async Task<(StockImportResult Result, bool IsProviderNotFound)> FetchAndInsertPrices<TResult>(
        StockEntity stock,
        DateTime? latestStored,
        ProviderAvailabilityStatus availability,
        IExternalDataProvider<ProviderResult<TResult>> provider,
        Func<TResult, IEnumerable<StockPriceData>?> getPriceHistory,
        Stopwatch stopwatch,
        CancellationToken cancellationToken) where TResult : class
    {
        if (!availability.IsKnown)
        {
            logger.LogDebug(
                "Skipping {Symbol} — {Provider} marked as unavailable",
                stock.Symbol, provider.ProviderName);
            return (StockImportResult.Success(0, 1, 0, stopwatch.Elapsed), false);
        }

        logger.LogInformation("Updating latest price for {Symbol} via {Provider}", stock.Symbol, provider.ProviderName);

        var snapshot = await provider.GetSnapshot(stock.Symbol, cancellationToken);

        if (snapshot?.IsNotFound is true)
        {
            logger.LogWarning("Symbol {Symbol} not found at {Provider}", stock.Symbol, provider.ProviderName);
            await availabilityService.SetAvailability(availability, false, cancellationToken);
            return (StockImportResult.Success(0, 1, 0, stopwatch.Elapsed), true);
        }

        if (snapshot?.IsSuccess != true || snapshot.Result is null)
        {
            logger.LogDebug("Price fetch for {Symbol} via {Provider} was unsuccessful", stock.Symbol, provider.ProviderName);
            return (StockImportResult.Success(0, 1, 0, stopwatch.Elapsed), false);
        }

        var priceHistory = getPriceHistory(snapshot.Result);
        var priceData = latestStored is null
            ? priceHistory?.ToList()
            : priceHistory?.Where(x => x.Date > latestStored).ToList();

        if (priceData is null || priceData.Count == 0)
            return (StockImportResult.Failure($"No price data available for {stock.Symbol}"), false);

        var prices = priceData.Select(p => p.ToStockPriceEntity(stock.Id)).ToList();
        await stockPriceRepository.Insert(prices, cancellationToken);
        return (StockImportResult.Success(prices.Count, 0, 0, stopwatch.Elapsed), false);
    }
}
