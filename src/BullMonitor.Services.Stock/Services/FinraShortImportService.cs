using System.Diagnostics;
using BullMonitor.Common.Enums;
using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Enums;
using BullMonitor.Mine.Abstractions.Finra;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions.Requests;
using BullMonitor.Services.Stock.Extensions;
using BullMonitor.Services.Stock.Interfaces;
using BullMonitor.Services.Stock.Models;
using Microsoft.Extensions.Logging;

namespace BullMonitor.Services.Stock.Services;

/// <summary>
/// Combined FINRA import service.
/// <para>
/// <b>Consolidated Short Interest (SI)</b> — bulk strategy: one paginated call fetches
/// the full universe per bi-weekly settlement cycle (~5 500 rows, 2.3 MB), then
/// records are matched to the local stock universe in-memory.  No per-symbol API
/// calls are required, which is both faster and more reliable.
/// </para>
/// <para>
/// <b>Short Volume Daily (SVR / regShoDaily)</b> — per-symbol strategy: each stock
/// is fetched individually because SVR is incremental (daily) and the full universe
/// per day is impractically large.
/// </para>
/// </summary>
internal sealed class FinraShortImportService(
    IStockService StockQuery,
    IProviderAvailabilityService AvailabilityService,
    IExternalDataProvider<ProviderResult<FinraData>> SnapshotProvider,
    IFinraShortInterestBulkProvider BulkSiProvider,
    IFinraShortInterestQueryService ShortInterestQuery,
    IEntityRepositoryService<FinraShortInterest> ShortInterestRepository,
    IFinraShortVolumeDailyQueryService ShortVolumeQuery,
    IEntityRepositoryService<FinraShortVolumeDaily> ShortVolumeRepository,
    IFinraShortQuery FinraShortQuery,
    IDateTimeProvider DateTimeProvider,
    ILogger<FinraShortImportService> Logger,
    SyncProgressService SyncProgress)
    : RatingImportServiceBase<FinraData, FinraShortInterest>(
        StockQuery,
        AvailabilityService,
        SnapshotProvider,
        ShortInterestQuery,
        ShortInterestRepository,
        DateTimeProvider,
        Logger,
        SyncProgress)
    , IFinraShortImportService
{
    private static readonly DateOnly DefaultSiBulkSince = new(2025, 1, 1);

    // ── SyncAll override: bulk SI then per-stock SVR ──────────────────────────

    public override async Task<StockImportResult> SyncAll(CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        var today = DateTimeProvider.Today;

        // ── 1. Bulk consolidated short interest ───────────────────────────────
        var latestSiDate = await ShortInterestQuery.GetLatestSettlementDate(cancellationToken);
        var siFromDate = latestSiDate ?? DefaultSiBulkSince;

        Logger.LogInformation("FINRA SI bulk fetch since {FromDate}", siFromDate);

        var allSiRecords = await BulkSiProvider.FetchSinceAsync(siFromDate, cancellationToken);

        int siImported = 0, siSkipped = 0;
        if (allSiRecords.Count > 0)
        {
            var stocks = await StockQuery.GetAllActive(cancellationToken);
            var symbolMap = stocks
                .DistinctBy(s => s.Symbol, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(s => s.Symbol, s => s.Id, StringComparer.OrdinalIgnoreCase);

            var matched = allSiRecords
                .Where(r => symbolMap.ContainsKey(r.Symbol))
                .GroupBy(r => r.Symbol)
                .ToList();

            Logger.LogInformation(
                "FINRA SI: {Total} records fetched, {Matched} stocks matched universe",
                allSiRecords.Count, matched.Count);

            foreach (var group in matched)
            {
                var stockId = symbolMap[group.Key];
                var incoming = group.OrderByDescending(r => r.SettlementDate).ToList();

                var existingDates = await ShortInterestQuery
                    .HasSettlementDates(
                        stockId,
                        incoming.Select(r => r.SettlementDate).ToList(),
                        cancellationToken);
                var existingSet = existingDates.ToHashSet();

                var newEntities = incoming
                    .Where(r => !existingSet.Contains(r.SettlementDate))
                    .Select(r => r.ToEntity(stockId, today))
                    .ToList();

                siSkipped += incoming.Count - newEntities.Count;

                if (newEntities.Count > 0)
                {
                    await ShortInterestRepository.Insert(newEntities, cancellationToken);
                    siImported += newEntities.Count;
                }
            }
        }

        Logger.LogInformation(
            "FINRA SI bulk complete: {Imported} inserted, {Skipped} already existed",
            siImported, siSkipped);

        // ── 2. Per-stock short volume daily (SVR) ─────────────────────────────
        // Delegate to the base-class SyncAll loop, but suppress SI in BuildRequestAsync
        // by passing a flag via a sentinel DataSetCall (SVR-only).
        var svrResult = await SyncSvrAllAsync(cancellationToken);

        stopwatch.Stop();
        var totalImported = siImported + svrResult.ItemsImported;
        var totalSkipped = siSkipped + svrResult.ItemsSkipped;
        SyncProgress.Finish(
            SyncProgressService.KeyFor(ProviderName.Finra),
            $"{totalImported} imported, {totalSkipped} skipped in {stopwatch.Elapsed.TotalSeconds:F1}s");

        return StockImportResult.Success(
            totalImported,
            totalSkipped,
            svrResult.ItemsUpdated,
            stopwatch.Elapsed);
    }

    // ── Per-stock SVR-only loop ───────────────────────────────────────────────

    private async Task<StockImportResult> SyncSvrAllAsync(CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        var stocks = await StockQuery.GetAllActive(cancellationToken);
        int imported = 0, skipped = 0, errors = 0;
        var today = DateTimeProvider.Today;
        var progressKey = SyncProgressService.KeyFor(ProviderName.Finra);

        SyncProgress.Start(progressKey, stocks.Count);

        var parallelOptions = new ParallelOptions
        {
            MaxDegreeOfParallelism = 4,
            CancellationToken = cancellationToken,
        };

        await Parallel.ForEachAsync(stocks, parallelOptions, async (stock, ct) =>
        {
            try
            {
                var freshness = await FinraShortQuery
                    .GetFreshness(stock.Id, today.AddDays(-14), ct);

                if (freshness.LatestShortVolumeDailyDate is { } latestSvr
                    && latestSvr >= DateTimeProvider.MostRecentTradingDay)
                {
                    Interlocked.Increment(ref skipped);
                    return;
                }

                var request = ExternalApiRequest.For(stock.Symbol,
                [
                    new DataSetCall(FinraDataSet.ShortVolumeDaily, Paginate: true,
                        Since: freshness.LatestShortVolumeDailyDate),
                ]);

                var result = await SnapshotProvider.GetSnapshot(request, ct);
                if (result is not { IsSuccess: true, Result: { } data }
                    || data.ShortVolumeDaily.Count == 0)
                {
                    Interlocked.Increment(ref skipped);
                    return;
                }

                var existingDates = await ShortVolumeQuery
                    .HasTradeDates(
                        stock.Id,
                        data.ShortVolumeDaily.Select(r => r.TradeDate).ToList(),
                        ct);

                var existingSet = existingDates.ToHashSet();

                var newEntities = data.ShortVolumeDaily
                    .Where(r => !existingSet.Contains(r.TradeDate))
                    .Select(r => r.ToEntity(stock.Id, today))
                    .ToList();

                Interlocked.Add(ref skipped, data.ShortVolumeDaily.Count - newEntities.Count);

                if (newEntities.Count > 0)
                {
                    await ShortVolumeRepository.Insert(newEntities, ct);
                    Interlocked.Add(ref imported, newEntities.Count);
                }
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "FINRA SVR sync failed for {Symbol}", stock.Symbol);
                Interlocked.Increment(ref errors);
            }
            finally
            {
                SyncProgress.Tick(progressKey);
            }
        });

        Logger.LogInformation(
            "FINRA SVR per-stock complete: {Imported} inserted, {Skipped} skipped, {Errors} errors in {Elapsed}",
            imported, skipped, errors, stopwatch.Elapsed);

        return StockImportResult.Success(imported, skipped, errors, stopwatch.Elapsed);
    }

    // ── RatingImportServiceBase hooks (used only for Sync(symbol) single-stock) ─

    protected override Task<HashSet<int>> GetAlreadySyncedAsync(CancellationToken cancellationToken)
        => Task.FromResult<HashSet<int>>([]);

    protected override async Task<ExternalApiRequest?> BuildRequestAsync(
        int stockId,
        string symbol,
        CancellationToken cancellationToken)
    {
        var freshness = await FinraShortQuery
            .GetFreshness(stockId, DateTimeProvider.Today.AddDays(-14), cancellationToken);

        var datasets = new List<DataSetCall>();

        if (!freshness.ShortInterestIsFresh)
            datasets.Add(new DataSetCall(FinraDataSet.ConsolidatedShortInterest, Paginate: false));

        if (freshness.LatestShortVolumeDailyDate is not { } latestSvr
            || latestSvr < DateTimeProvider.MostRecentTradingDay)
            datasets.Add(new DataSetCall(FinraDataSet.ShortVolumeDaily, Paginate: true,
                Since: freshness.LatestShortVolumeDailyDate));

        return datasets.Count > 0 ? ExternalApiRequest.For(symbol, datasets) : null;
    }

    protected override FinraShortInterest? ToEntity(FinraData data, int stockId, DateOnly date)
        => data.ShortInterests.Count > 0
            ? data.ShortInterests
                .OrderByDescending(r => r.SettlementDate)
                .First()
                .ToEntity(stockId, date)
            : null;

    protected override async Task AlsoSync(
        FinraData data,
        int stockId,
        string symbol,
        DateOnly date,
        CancellationToken cancellationToken)
    {
        if (data.ShortInterests.Count > 0)
        {
            var existingDates = await ShortInterestQuery
                .HasSettlementDates(
                    stockId,
                    data.ShortInterests.Select(x => x.SettlementDate).ToList(),
                    cancellationToken);
            var existingSet = existingDates.ToHashSet();

            var newEntities = data.ShortInterests
                .Where(s => !existingSet.Contains(s.SettlementDate))
                .Select(s => s.ToEntity(stockId, date))
                .ToList();

            if (newEntities.Count > 0)
                await ShortInterestRepository.Insert(newEntities, cancellationToken);
        }

        if (data.ShortVolumeDaily.Count > 0)
        {
            var existingDates = await ShortVolumeQuery
                .HasTradeDates(
                    stockId,
                    data.ShortVolumeDaily.Select(r => r.TradeDate).ToList(),
                    cancellationToken);
            var existingSet = existingDates.ToHashSet();

            var newEntities = data.ShortVolumeDaily
                .Where(r => !existingSet.Contains(r.TradeDate))
                .Select(r => r.ToEntity(stockId, date))
                .ToList();

            if (newEntities.Count > 0)
                await ShortVolumeRepository.Insert(newEntities, cancellationToken);
        }
    }
}
