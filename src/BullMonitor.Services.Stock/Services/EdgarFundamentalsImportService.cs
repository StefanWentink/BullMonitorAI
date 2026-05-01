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
public sealed class EdgarFundamentalsImportService(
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
    private static readonly TimeSpan FreshnessWindow = TimeSpan.FromDays(7);

    // ── Public API ────────────────────────────────────────────────────────────

    public async Task<StockImportResult> SyncAll(CancellationToken cancellationToken)
    {
        var sw = Stopwatch.StartNew();
        var stocks  = await StockQuery.GetAllActive(cancellationToken);
        var today   = DateTimeProvider.Today;
        var minFresh = DateOnly.FromDateTime(DateTime.UtcNow - FreshnessWindow);

        var progressKey    = SyncProgressService.KeyFor(Provider.ProviderName);
        var alreadySynced  = await FundamentalQuery.GetStockIdsWithRatingOnOrAfter(minFresh, cancellationToken);
        var availabilities = await AvailabilityService.GetAllAvailabilities(Provider.ProviderName, cancellationToken);

        Logger.LogInformation(
            "EDGAR sync — {Total} stocks, {Synced} already fresh",
            stocks.Count, alreadySynced.Count);

        SyncProgress.Start(progressKey, stocks.Count);

        int imported = 0, skipped = 0, failed = 0;

        foreach (var stock in stocks)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                if (alreadySynced.Contains(stock.Id))
                {
                    skipped++;
                    SyncProgress.Tick(progressKey);
                    continue;
                }

                var availability = availabilities.GetValueOrDefault(stock.Id)
                    ?? new ProviderAvailabilityStatus { StockId = stock.Id, Provider = Provider.ProviderName };

                if (!availability.IsKnown)
                {
                    skipped++;
                    SyncProgress.Tick(progressKey);
                    continue;
                }

                var result = await Provider.GetSnapshot(stock.Symbol, cancellationToken);

                if (result is null || !result.IsSuccess || result.Result is null)
                {
                    await AvailabilityService.SetAvailability(availability, false, cancellationToken);
                    failed++;
                    SyncProgress.Tick(progressKey);
                    continue;
                }

                await AvailabilityService.SetAvailability(availability, true, cancellationToken);

                var existingKeys = await FundamentalQuery.GetExistingKeysAsync(stock.Id, cancellationToken);
                var newRows = result.Result.ToNewEntities(stock.Id, today, existingKeys);

                if (newRows.Count > 0)
                {
                    await FundamentalRepository.Insert(newRows, cancellationToken);
                    Logger.LogDebug("EDGAR {Symbol}: inserted {Count} new facts", stock.Symbol, newRows.Count);
                }

                imported++;
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "EDGAR sync failed for {Symbol}", stock.Symbol);
                failed++;
            }
            finally
            {
                SyncProgress.Tick(progressKey);
            }
        }

        SyncProgress.Finish(progressKey, $"{imported} imported, {skipped} skipped in {sw.Elapsed.TotalSeconds:F1}s");
        Logger.LogInformation(
            "EDGAR sync complete in {Elapsed:F1}s — imported={I}, skipped={S}, failed={F}",
            sw.Elapsed.TotalSeconds, imported, skipped, failed);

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
