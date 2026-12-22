using System.Diagnostics;
using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions.TipRanks;
using BullMonitor.Mine.Abstractions.YahooFinance;
using BullMonitor.Mine.Polygon.Providers;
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
internal sealed class StockPriceImportService(
    IExternalDataProvider<ProviderResult<TipRanksPriceData>> tipRanksPriceProvider,
    IExternalDataProvider<ProviderResult<YahooFinanceData>> yahooPriceProvider,
    IExternalDataProvider<ProviderResult<YahooFinanceBenchmarkData>> benchmarkPriceProvider,
    IPolygonGroupedDailyProvider polygonProvider,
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
                syncProgress.Tick("prices");
                break;
            }
            syncProgress.Tick("prices");
        }

        stopwatch.Stop();
        logger.LogInformation(
            "Price sync completed: {Imported} inserted, {Updated} updated, {Failed} failed in {Elapsed}",
            imported, updated, failed, stopwatch.Elapsed);
        var summary = $"{imported} inserted, {updated} updated, {failed} failed in {stopwatch.Elapsed.TotalSeconds:F1}s";
        if (failed > 0)
        {
            var message = $"Price sync stopped after a failure: {summary}";
            syncProgress.Finish("prices", message);
            return new StockImportResult
            {
                IsSuccess = false,
                ErrorMessage = message,
                ItemsImported = imported,
                ItemsUpdated = updated,
                Duration = stopwatch.Elapsed
            };
        }

        syncProgress.Finish("prices", summary);
        return StockImportResult.Success(imported, 0, updated, stopwatch.Elapsed);
    }

    // ── Polygon bulk fill ─────────────────────────────────────────────────────────

    /// <inheritdoc />
    public async Task<StockImportResult> BulkFillFromPolygon(CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        var lastTradingDay = dateTimeProvider.MostRecentTradingDay;

        // Get all active stocks with their latest stored price date
        var stocksWithPrices = await stockQuery.GetAllActiveIncludingLatestPrice(cancellationToken);

        if (stocksWithPrices.Count == 0)
            return StockImportResult.Success(0, 0, 0, stopwatch.Elapsed);

        // Stocks without history start with the most recent seven calendar days.
        var initialHistoryCutoff = lastTradingDay.AddDays(-7);
        var oldestLatest = stocksWithPrices
            .Select(stock => stock.LatestPrice ?? initialHistoryCutoff)
            .Min();

        // Polygon free tier has a ~1-day delay on grouped daily data.
        // Before ~12:00 UTC the previous trading day's data may not be available yet.
        var now = dateTimeProvider.UtcNow;
        var today = dateTimeProvider.Today;
        var polygonCutoff = lastTradingDay < today
            ? lastTradingDay                              // last trading day is in the past — always safe
            : now.Hour >= 12
                ? lastTradingDay                          // after noon UTC — yesterday's data is available
                : lastTradingDay.AddDays(-1);             // before noon — exclude yesterday to be safe

        // Build the list of trading days we need to fill
        var datesToFill = new List<DateOnly>();
        var current = oldestLatest.AddDays(1);
        while (current <= polygonCutoff)
        {
            if (current.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday))
                datesToFill.Add(current);
            current = current.AddDays(1);
        }

        if (datesToFill.Count == 0)
        {
            logger.LogInformation("Polygon bulk fill: all prices up to date ({Date})", lastTradingDay);
            return StockImportResult.Success(0, 0, 0, stopwatch.Elapsed);
        }

        logger.LogInformation(
            "Polygon bulk fill: {Days} trading days to fill ({From} → {To}) for {Stocks} stocks",
            datesToFill.Count, datesToFill[0], datesToFill[^1], stocksWithPrices.Count);

        syncProgress.Start("polygon-prices", datesToFill.Count);

        // Build a lookup: symbol → (stockId, latestStoredDate) for fast matching
        var stockLookup = stocksWithPrices
            .GroupBy(s => s.Stock.Symbol)
            .ToDictionary(
                g => g.Key,
                g => g.Select(s => (s.Stock.Id, s.LatestPrice)).OrderByDescending(s => s.LatestPrice).First(),
                StringComparer.OrdinalIgnoreCase);


        var idToSymbol = stocksWithPrices.ToDictionary(s => s.Stock.Id, s => s.Stock.Symbol);

        var totalInserted = 0;
        var unmatchedTickers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var date in datesToFill)
        {
            var result = await polygonProvider.GetGroupedDaily(date, cancellationToken);

            if (result is null || result.IsForbidden)
            {
                stopwatch.Stop();
                var message = result is null
                    ? $"Polygon price sync stopped: failed to fetch {date:yyyy-MM-dd}"
                    : $"Polygon price sync stopped: access forbidden for {date:yyyy-MM-dd}";
                logger.LogWarning("{Message}", message);
                syncProgress.Tick("polygon-prices");
                syncProgress.Finish("polygon-prices", message);
                return new StockImportResult
                {
                    IsSuccess = false,
                    ErrorMessage = message,
                    ItemsImported = totalInserted,
                    Duration = stopwatch.Elapsed
                };
            }

            var toInsert = new List<StockPrice>();

            var stockWithPriceMissingForDate = stockLookup
                .Where(x => (x.Value.LatestPrice ?? initialHistoryCutoff) < date)
                .ToList();

            var missingSymbols = new HashSet<string>(
                stockWithPriceMissingForDate.Select(y => y.Key),
                StringComparer.OrdinalIgnoreCase);

            var stocksWithFoundPrices = result
                .Bars
                .Where(x => missingSymbols.Contains(x.Key))
                .ToList();

            var foundSymbols = new HashSet<string>(
                stocksWithFoundPrices.Select(x => x.Key),
                StringComparer.OrdinalIgnoreCase);

            var stocksWithoutFoundPrices = stockWithPriceMissingForDate
                .Where(symbol => !foundSymbols.Contains(symbol.Key))
                .ToList();

            logger.LogDebug("Polygon {Date}: found price data for {Count} stock", date, stocksWithFoundPrices.Count);
            if (result.Bars.Count > 0 && stocksWithoutFoundPrices.Count > 0)
                logger.LogWarning("Polygon {Date}: no bar for {Count} tracked stocks; later prices may leave interior gaps", date, stocksWithoutFoundPrices.Count);
            logger.LogDebug("Polygon {Date}: missing symbols: {Symbols}", date, string.Join(", ", stocksWithoutFoundPrices.Select(stock => stock.Key)));

            foreach (var kvp in stocksWithFoundPrices)
            {
                if (!stockLookup.TryGetValue(kvp.Key, out var info))
                {
                    unmatchedTickers.Add(kvp.Key);
                    continue; // not a tracked stock
                }

                // Only insert if this date is newer than the stock's latest stored price
                if (info.LatestPrice.HasValue && date <= info.LatestPrice.Value)
                    continue;

                toInsert.Add(new StockPrice
                {
                    StockId = info.Id,
                    Date = date,
                    Open = kvp.Value.Open,
                    High = kvp.Value.High,
                    Low = kvp.Value.Low,
                    Close = kvp.Value.Close,
                    AdjustedClose = kvp.Value.AdjustedClose,
                    Volume = kvp.Value.Volume,
                });
            }

            if (toInsert.Count > 0)
            {
                await stockPriceRepository.Insert(toInsert, cancellationToken);
                totalInserted += toInsert.Count;

                // Update local lookup so subsequent days don't re-insert
                foreach (var price in toInsert)
                {
                    var sym = idToSymbol[price.StockId];
                    stockLookup[sym] = (price.StockId, price.Date);
                }

                logger.LogDebug("Polygon {Date}: inserted {Count} bars", date, toInsert.Count);
            }

            syncProgress.Tick("polygon-prices");
        }

        stopwatch.Stop();

        if (unmatchedTickers.Count > 0)
        {
            // Log tracked symbols that Polygon returned but we couldn't match
            var trackedButUnmatched = unmatchedTickers
                .Where(t => stockLookup.Keys.Any(k => k.Contains(t) || t.Contains(k)))
                .Take(20)
                .ToList();

            logger.LogWarning(
                "Polygon bulk fill: {UnmatchedCount} unmatched tickers total. Potential near-matches with tracked stocks: [{NearMatches}]",
                unmatchedTickers.Count,
                string.Join(", ", trackedButUnmatched));
        }

        logger.LogInformation(
            "Polygon bulk fill complete: {Inserted} bars inserted across {Days} days in {Elapsed}",
            totalInserted, datesToFill.Count, stopwatch.Elapsed);
        syncProgress.Finish("polygon-prices",
            $"{totalInserted} bars across {datesToFill.Count} days in {stopwatch.Elapsed.TotalSeconds:F1}s");

        return StockImportResult.Success(totalInserted, 0, 0, stopwatch.Elapsed);
    }

    // ── Core orchestration ────────────────────────────────────────────────────────

    private async Task<StockImportResult> UpdateLatestPriceCore(
        StockEntity stock,
        DateOnly? latestStored,
        ProviderAvailabilityStatus tipRanksAvailability,
        CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();

        var lastTradingDay = dateTimeProvider.MostRecentTradingDay;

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
                    stock,
                    latestStored,
                    tipRanksAvailability,
                    tipRanksPriceProvider,
                    d => d.PriceHistory,
                    stopwatch,
                    cancellationToken);

                if (!tipNotFound) return tipResult;
            }

            if (!options.Value.EnableYahooFallback)
                return StockImportResult.Success(0, 1, 0, stopwatch.Elapsed);

            logger.LogDebug(
                "{Symbol} unavailable on {Provider}, trying {Fallback}",
                stock.Symbol, tipRanksPriceProvider.ProviderName, yahooPriceProvider.ProviderName);

            return await FetchPriceFromYahooAsync(stock, latestStored, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error updating price for {Symbol}", stock.Symbol);
            return StockImportResult.Failure(ex.Message);
        }
    }

    // ── Benchmark-specific (Yahoo-direct) path ────────────────────────────────────

    /// <inheritdoc />
    public async Task<StockImportResult> UpdateLatestBenchmarkPrice(
        string symbol,
        CancellationToken cancellationToken)
    {
        try
        {
            var stockIncludingLatestPrice = await stockQuery.GetIncludingLatestPrice(symbol, cancellationToken);
            if (stockIncludingLatestPrice is null)
                return StockImportResult.Failure(
                    $"Benchmark '{symbol}' not found — run POST /api/seed/benchmarks first.");

            var lastTradingDay = dateTimeProvider.MostRecentTradingDay;
            if (stockIncludingLatestPrice.LatestPrice >= lastTradingDay)
            {
                logger.LogDebug("Benchmark {Symbol} already up to date ({Date:yyyy-MM-dd})",
                    symbol, stockIncludingLatestPrice.LatestPrice);
                return StockImportResult.Success(0, 1, 0, TimeSpan.Zero);
            }

            return await FetchBenchmarkPriceFromYahooAsync(
                stockIncludingLatestPrice.Stock,
                stockIncludingLatestPrice.LatestPrice,
                cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error updating benchmark price for {Symbol}", symbol);
            return StockImportResult.Failure(ex.Message);
        }
    }

    /// <summary>
    /// Fetches and inserts prices via the Yahoo Finance fallback (regular stocks).
    /// </summary>
    private async Task<StockImportResult> FetchPriceFromYahooAsync(
        StockEntity stock,
        DateOnly? latestStored,
        CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        var yahooAvailability = await availabilityService
            .GetAvailability(stock.Id, yahooPriceProvider.ProviderName, cancellationToken);

        var (result, _) = await FetchAndInsertPrices(
            stock, latestStored, yahooAvailability,
            yahooPriceProvider, d => d.PriceHistory,
            stopwatch, cancellationToken);

        return result;
    }

    /// <summary>
    /// Fetches and inserts prices via the benchmark-specific Yahoo Finance provider.
    /// Skips the quote-summary endpoint that fails for ETFs.
    /// </summary>
    private async Task<StockImportResult> FetchBenchmarkPriceFromYahooAsync(
        StockEntity stock,
        DateOnly? latestStored,
        CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        var availability = await availabilityService
            .GetAvailability(stock.Id, benchmarkPriceProvider.ProviderName, cancellationToken);

        var (result, _) = await FetchAndInsertPrices(
            stock, latestStored, availability,
            benchmarkPriceProvider, d => d.PriceHistory,
            stopwatch, cancellationToken);

        return result;
    }

    // ── Provider-agnostic fetch helper ────────────────────────────────────────────

    /// <summary>
    /// Availability-aware fetch-and-insert loop shared by all price providers.
    /// Returns <c>isProviderNotFound = true</c> when the symbol is unknown to this
    /// provider so the caller can decide whether to invoke a fallback.
    /// </summary>
    private async Task<(StockImportResult Result, bool IsProviderNotFound)> FetchAndInsertPrices<TResult>(
        StockEntity stock,
        DateOnly? latestStored,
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
            var message = $"Price fetch for {stock.Symbol} via {provider.ProviderName} failed: {snapshot?.ErrorMessage ?? "no data returned"}";
            logger.LogWarning("{Message}", message);
            return (StockImportResult.Failure(message), false);
        }

        var priceHistory = getPriceHistory(snapshot.Result);
        var priceData = latestStored is null
            ? priceHistory?.ToList()
            : priceHistory?.Where(x => x.Date > latestStored).ToList();

        if (priceData is null || priceData.Count == 0)
        {
            // No new bars available — signal as "not found" so Yahoo fallback can activate.
            // This handles the case where TipRanks stock-historical-prices returns an empty
            // price array (endpoint degraded) despite the symbol being valid.
            logger.LogDebug(
                "No new price bars from {Provider} for {Symbol} (latest stored: {Date})",
                provider.ProviderName, stock.Symbol, latestStored);
            return (StockImportResult.Success(0, 1, 0, stopwatch.Elapsed), true);
        }

        var prices = priceData.Select(p => p.ToEntity(stock.Id)).ToList();
        await stockPriceRepository.Insert(prices, cancellationToken);
        return (StockImportResult.Success(prices.Count, 0, 0, stopwatch.Elapsed), false);
    }
}
