using System.Diagnostics;
using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Edgar;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Services.Stock.Extensions;
using BullMonitor.Services.Stock.Interfaces;
using BullMonitor.Services.Stock.Models;
using Microsoft.Extensions.Logging;

namespace BullMonitor.Services.Stock.Services;

/// <summary>
/// Syncs SEC EDGAR XBRL fundamentals for all active stocks.
/// EDGAR data is time-series (quarterly filings going back 15+ years), so
/// this service uses a delta-insert strategy:
/// <list type="bullet">
///   <item>If any row for a stock was synced within the past 7 days → skip.</item>
///   <item>Otherwise: fetch the full companyfacts payload (cached in Redis/memory for 12 h),
///         compare (Concept, PeriodEnd, Form) keys against existing DB rows,
///         and insert only genuinely new facts.</item>
/// </list>
/// </summary>
internal sealed class EdgarFundamentalsImportService(
    IStockService StockQuery,
    IProviderAvailabilityService AvailabilityService,
    IExternalDataProvider<ProviderResult<EdgarFundamentalsData>> Provider,
    IEdgarFundamentalQueryService FundamentalQuery,
    IEntityRepositoryService<EdgarFundamental> FundamentalRepository,
    IDateTimeProvider DateTimeProvider,
    ILogger<EdgarFundamentalsImportService> Logger,
    SyncProgressService SyncProgress)
    : IEdgarFundamentalsImportService
{
    private static readonly TimeSpan FreshnessWindow       = TimeSpan.FromDays(7);
    private static readonly TimeSpan UnavailableRetryWindow = TimeSpan.FromDays(30);

    // ── Public API ────────────────────────────────────────────────────────────

    public async Task<StockImportResult> SyncAll(CancellationToken cancellationToken)
    {
        var sw = Stopwatch.StartNew();
        var stocks  = await StockQuery.GetAllActive(cancellationToken);
        var today   = DateTimeProvider.Today;
        var minFresh = DateTime.UtcNow - FreshnessWindow;

        var progressKey    = SyncProgressService.KeyFor(Provider.ProviderName);
        var availabilities = await AvailabilityService.GetAllAvailabilities(Provider.ProviderName, cancellationToken);

        // Determine which stocks actually need a network call.
        var stocksToSync = stocks
            .Where(s =>
            {
                var a = availabilities.GetValueOrDefault(s.Id);
                if (a is null) return true;
                if (a.LastSyncedAt >= minFresh) return false;
                if (!a.IsKnown && a.LastUnavailableAt >= DateTime.UtcNow - UnavailableRetryWindow) return false;
                return true;
            })
            .ToList();

        int freshCount = stocks.Count - stocksToSync.Count;

        Logger.LogInformation(
            "EDGAR sync — {Total} stocks, {Synced} already fresh (skipping), {ToSync} to fetch",
            stocks.Count, freshCount, stocksToSync.Count);

        SyncProgress.Start(progressKey, stocks.Count);

        // ── Single bulk DB query for all existing keys ────────────────────────
        // Replaces N individual GetExistingKeysAsync calls (one per stock) with one
        // query that returns all (StockId, Concept, PeriodEnd, Form) rows at once.
        var allStockIds = stocksToSync.Select(s => s.Id).ToList();
        var allExistingKeys = allStockIds.Count > 0
            ? await FundamentalQuery.GetAllExistingKeysAsync(allStockIds, cancellationToken)
            : new Dictionary<int, HashSet<(string Concept, DateOnly PeriodEnd, string Form)>>();

        Logger.LogDebug("EDGAR bulk key pre-load: {StockCount} stocks, {KeyCount} existing facts loaded",
            allStockIds.Count,
            allExistingKeys.Values.Sum(s => s.Count));

        int imported = 0, skipped = freshCount, failed = 0, newFacts = 0;

        // ── Parallelism: EDGAR allows 600 req/min; 10 concurrent workers keeps us
        //    well inside that limit while fully saturating network I/O.
        var parallelOptions = new ParallelOptions
        {
            MaxDegreeOfParallelism = 10,
            CancellationToken = cancellationToken,
        };

        await Parallel.ForEachAsync(stocksToSync, parallelOptions, async (stock, ct) =>
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                var availability = availabilities.GetValueOrDefault(stock.Id)
                    ?? new ProviderAvailabilityStatus { StockId = stock.Id, Provider = Provider.ProviderName };

                var result = await Provider.GetSnapshot(stock.Symbol, ct);

                if (result is null || !result.IsSuccess || result.Result is null)
                {
                    await AvailabilityService.SetAvailability(availability, false, ct);
                    Interlocked.Increment(ref failed);
                    SyncProgress.Tick(progressKey);
                    return;
                }

                await AvailabilityService.SetAvailability(availability, true, ct);

                // Use the pre-loaded key set; fall back to empty if this stock had no rows.
                var existingKeys = allExistingKeys.GetValueOrDefault(stock.Id) ?? [];
                var newRows = result.Result.ToNewEntities(stock.Id, today, existingKeys);

                if (newRows.Count > 0)
                {
                    await FundamentalRepository.Insert(newRows, ct);
                    Interlocked.Add(ref newFacts, newRows.Count);
                    Logger.LogDebug("EDGAR {Symbol}: inserted {Count} new facts", stock.Symbol, newRows.Count);
                }

                Interlocked.Increment(ref imported);
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "EDGAR sync failed for {Symbol}", stock.Symbol);
                Interlocked.Increment(ref failed);
            }
            finally
            {
                SyncProgress.Tick(progressKey);
            }
        });

        SyncProgress.Finish(progressKey, $"{imported} fetched ({newFacts} new facts), {skipped} skipped in {sw.Elapsed.TotalSeconds:F1}s");
        Logger.LogInformation(
            "EDGAR sync complete in {Elapsed:F1}s — fetched={I}, newFacts={NF}, skipped={S}, failed={F}",
            sw.Elapsed.TotalSeconds, imported, newFacts, skipped, failed);

        return StockImportResult.Success(imported, skipped, 0, sw.Elapsed);
    }

    public async Task<StockImportResult> Sync(string symbol, CancellationToken cancellationToken)
    {
        var sw    = Stopwatch.StartNew();
        var today = DateTimeProvider.Today;
        var stock = (await StockQuery.GetAllActive(cancellationToken))
            .FirstOrDefault(s => s.Symbol.Equals(symbol, StringComparison.OrdinalIgnoreCase));

        if (stock is null)
        {
            Logger.LogWarning("EDGAR sync: symbol '{Symbol}' not found", symbol);
            return StockImportResult.Failure($"Symbol '{symbol}' not found");
        }

        var availability = await AvailabilityService.GetAvailability(stock.Id, Provider.ProviderName, cancellationToken);

        var result = await Provider.GetSnapshot(symbol, cancellationToken);
        if (result is null || !result.IsSuccess || result.Result is null)
        {
            await AvailabilityService.SetAvailability(availability, false, cancellationToken);
            return StockImportResult.Failure($"Provider returned no data for '{symbol}'");
        }

        await AvailabilityService.SetAvailability(availability, true, cancellationToken);

        var existingKeys = await FundamentalQuery.GetExistingKeysAsync(stock.Id, cancellationToken);
        var newRows = result.Result.ToNewEntities(stock.Id, today, existingKeys);

        if (newRows.Count > 0)
            await FundamentalRepository.Insert(newRows, cancellationToken);

        Logger.LogInformation(
            "EDGAR {Symbol}: inserted {Count} new facts in {Elapsed:F1}s",
            symbol, newRows.Count, sw.Elapsed.TotalSeconds);

        return StockImportResult.Success(newRows.Count > 0 ? 1 : 0, newRows.Count == 0 ? 1 : 0, 0, sw.Elapsed);
    }
}
