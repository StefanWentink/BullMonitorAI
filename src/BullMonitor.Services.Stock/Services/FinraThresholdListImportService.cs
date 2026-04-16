using System.Diagnostics;
using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions.Finra;
using BullMonitor.Services.Stock.Extensions;
using BullMonitor.Services.Stock.Interfaces;
using BullMonitor.Services.Stock.Models;
using Microsoft.Extensions.Logging;

namespace BullMonitor.Services.Stock.Services;

/// <summary>
/// Bulk import service for the FINRA <c>thresholdList</c> dataset.
/// Unlike the per-symbol short-interest service this fetches the full cross-universe
/// result in one paginated run, matches records against the active stock universe
/// in-memory, and inserts only rows that are not yet in the database.
/// </summary>
public sealed class FinraThresholdListImportService(
    IStockService StockService,
    IFinraThresholdListProvider Provider,
    IFinraThresholdListQueryService QueryService,
    IEntityRepositoryService<FinraThresholdList> Repository,
    IDateTimeProvider DateTimeProvider,
    ILogger<FinraThresholdListImportService> Logger)
    : IFinraThresholdListImportService
{
    private static readonly DateOnly DefaultFromDate = new(2025, 1, 1);

    public async Task<StockImportResult> SyncAll(CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();

        // 1. Start from the latest stored trade date so we never re-fetch old rows.
        var latestDate = await QueryService.GetLatestTradeDate(cancellationToken);
        var fromDate = latestDate ?? DefaultFromDate;

        Logger.LogInformation("Syncing FINRA thresholdList since {FromDate}", fromDate);

        // 2. Bulk-fetch all new records from FINRA (paginated internally).
        var records = await Provider.FetchSinceAsync(fromDate, cancellationToken);

        if (records.Count == 0)
        {
            Logger.LogInformation("FINRA thresholdList: no new records since {FromDate}", fromDate);
            return StockImportResult.Success(0, 0, 0, stopwatch.Elapsed);
        }

        // 3. Build symbol → stockId lookup from the active universe (one DB round-trip).
        var stocks = await StockService.GetAllActive(cancellationToken);
        var symbolMap = stocks.ToDictionary(s => s.Symbol, s => s.Id, StringComparer.OrdinalIgnoreCase);

        // 4. Filter to our universe and map to entities.
        var today = DateTimeProvider.Today;
        var candidates = records
            .Where(r => symbolMap.ContainsKey(r.Symbol))
            .Select(r => r.ToEntity(symbolMap[r.Symbol], today))
            .ToList();

        Logger.LogInformation(
            "FINRA thresholdList: {Total} records fetched, {Matched} matched active universe",
            records.Count, candidates.Count);

        if (candidates.Count == 0)
            return StockImportResult.Success(0, records.Count, 0, stopwatch.Elapsed);

        // 5. Deduplicate per stock: one DB call per stock to check which trade dates already exist,
        //    then insert only the genuinely new rows.
        var grouped = candidates.GroupBy(e => e.StockId).ToList();
        int imported = 0, skipped = 0;

        foreach (var group in grouped)
        {
            var tradeDates = group.Select(e => e.TradeDate).Distinct().ToList();
            var existing = await QueryService.HasTradeDates(group.Key, tradeDates, cancellationToken);
            var existingSet = existing.ToHashSet();

            var newEntities = group.Where(e => !existingSet.Contains(e.TradeDate)).ToList();
            skipped += group.Count() - newEntities.Count;

            if (newEntities.Count == 0)
                continue;

            await Repository.Insert(newEntities, cancellationToken);
            imported += newEntities.Count;
        }

        stopwatch.Stop();
        Logger.LogInformation(
            "FINRA thresholdList sync complete: {Imported} imported, {Skipped} skipped in {Elapsed}",
            imported, skipped, stopwatch.Elapsed);

        return StockImportResult.Success(imported, skipped, 0, stopwatch.Elapsed);
    }
}
