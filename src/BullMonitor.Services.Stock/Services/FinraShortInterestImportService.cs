using System.Diagnostics;
using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Services.Stock.Interfaces;
using BullMonitor.Services.Stock.Models;
using Microsoft.Extensions.Logging;
using StockEntity = BullMonitor.Data.Abstractions.Entities.Stock;

namespace BullMonitor.Services.Stock.Services;

/// <summary>
/// Syncs FINRA data for all active stocks in a single call:
/// <list type="bullet">
///   <item><c>consolidatedShortInterest</c> — biweekly short positions for NYSE/NASD exchange stocks.</item>
///   <item><c>thresholdList</c> — daily Reg SHO / Rule 4320 threshold securities.</item>
/// </list>
/// Strategy: one bulk API call per dataset downloads all records since the last stored date.
/// Records are matched to the stock universe in-memory and batch-inserted in a single DB round-trip.
/// </summary>
public sealed class FinraShortInterestImportService(
    IStockService StockService,
    IFinraBulkProvider Provider,
    IFinraShortInterestQueryService QueryService,
    IEntityRepositoryService<FinraShortInterest> Repository,
    IFinraThresholdListQueryService ThresholdQueryService,
    IEntityRepositoryService<FinraThresholdList> ThresholdRepository,
    IDateTimeProvider DateTimeProvider,
    ILogger<FinraShortInterestImportService> Logger)
    : IFinraShortInterestImportService
{
    public async Task<StockImportResult> SyncAll(CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();

        // Load stock universe once — shared by both syncs to avoid a second DB round-trip.
        var stocks        = await StockService.GetAllActive(cancellationToken);
        var stockBySymbol = stocks.ToDictionary(s => s.Symbol, StringComparer.OrdinalIgnoreCase);
        var today         = DateTimeProvider.Today;

        var (siImported, siSkipped) = await SyncShortInterestAsync(stockBySymbol, today, cancellationToken);
        var (tlImported, tlSkipped) = await SyncThresholdListAsync(stockBySymbol, today, cancellationToken);

        stopwatch.Stop();
        Logger.LogInformation(
            "FINRA sync completed: {Imported} inserted ({SI} short interest, {TL} threshold list), " +
            "{Skipped} skipped (not in universe) in {Elapsed:F1}s",
            siImported + tlImported, siImported, tlImported,
            siSkipped + tlSkipped, stopwatch.Elapsed.TotalSeconds);

        return StockImportResult.Success(siImported + tlImported, siSkipped + tlSkipped, 0, stopwatch.Elapsed);
    }

    // ── consolidatedShortInterest ─────────────────────────────────────────────

    private async Task<(int imported, int skipped)> SyncShortInterestAsync(
        Dictionary<string, StockEntity> stockBySymbol, DateOnly today, CancellationToken cancellationToken)
    {
        var latestSyncedDate    = await QueryService.GetLatestSettlementDate(cancellationToken);
        var sinceAccountingDate = latestSyncedDate.HasValue
            ? latestSyncedDate.Value.ToString("yyyyMMdd")
            : "20250101";

        var finraRecords = await Provider.GetShortInterestSince(sinceAccountingDate, cancellationToken);

        if (finraRecords.Count == 0)
        {
            Logger.LogInformation("FINRA: no new short interest records since {Since}", sinceAccountingDate);
            return (0, 0);
        }

        var newRecords = latestSyncedDate.HasValue
            ? finraRecords.Where(r => r.SettlementDate > latestSyncedDate.Value).ToList()
            : [.. finraRecords];

        if (newRecords.Count == 0)
        {
            Logger.LogInformation(
                "FINRA: all {Count} short interest records already stored (latest date = {Date})",
                finraRecords.Count, latestSyncedDate);
            return (0, 0);
        }

        var toInsert = new List<FinraShortInterest>(newRecords.Count);
        var skipped  = 0;

        foreach (var record in newRecords)
        {
            if (!stockBySymbol.TryGetValue(record.Symbol, out var stock))
            {
                skipped++;
                continue;
            }

            toInsert.Add(new FinraShortInterest
            {
                StockId                       = stock.Id,
                SettlementDate                = record.SettlementDate,
                SyncDate                      = today,
                CurrentShortPositionQuantity  = record.CurrentShortPositionQuantity,
                PreviousShortPositionQuantity = record.PreviousShortPositionQuantity,
                AverageDailyVolumeQuantity    = record.AverageDailyVolumeQuantity,
                DaysToCoverQuantity           = record.DaysToCoverQuantity,
                ChangePercent                 = record.ChangePercent,
                MarketClassCode               = record.MarketClassCode,
            });
        }

        if (toInsert.Count > 0)
            await Repository.Insert(toInsert, cancellationToken);

        return (toInsert.Count, skipped);
    }

    // ── thresholdList ─────────────────────────────────────────────────────────

    private async Task<(int imported, int skipped)> SyncThresholdListAsync(
        Dictionary<string, StockEntity> stockBySymbol, DateOnly today, CancellationToken cancellationToken)
    {
        var latestTradeDate = await ThresholdQueryService.GetLatestTradeDate(cancellationToken);
        var sinceTradeDate  = latestTradeDate.HasValue
            ? latestTradeDate.Value.ToString("yyyyMMdd")
            : "20250101";

        var finraRecords = await Provider.GetThresholdListSince(sinceTradeDate, cancellationToken);

        if (finraRecords.Count == 0)
        {
            Logger.LogInformation("FINRA: no new threshold list records since {Since}", sinceTradeDate);
            return (0, 0);
        }

        var newRecords = latestTradeDate.HasValue
            ? finraRecords.Where(r => r.TradeDate > latestTradeDate.Value).ToList()
            : [.. finraRecords];

        if (newRecords.Count == 0)
        {
            Logger.LogInformation(
                "FINRA: all {Count} threshold list records already stored (latest date = {Date})",
                finraRecords.Count, latestTradeDate);
            return (0, 0);
        }

        var toInsert = new List<FinraThresholdList>(newRecords.Count);
        var skipped  = 0;

        foreach (var record in newRecords)
        {
            if (!stockBySymbol.TryGetValue(record.Symbol, out var stock))
            {
                skipped++;
                continue;
            }

            toInsert.Add(new FinraThresholdList
            {
                StockId             = stock.Id,
                TradeDate           = record.TradeDate,
                SyncDate            = today,
                RegShoThresholdFlag = record.RegShoThresholdFlag,
                Rule4320Flag        = record.Rule4320Flag,
                ThresholdListFlag   = record.ThresholdListFlag,
                MarketClassCode     = record.MarketClassCode,
            });
        }

        if (toInsert.Count > 0)
            await ThresholdRepository.Insert(toInsert, cancellationToken);

        return (toInsert.Count, skipped);
    }
}
