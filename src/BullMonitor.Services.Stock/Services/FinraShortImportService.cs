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
using Microsoft.Extensions.Logging;

namespace BullMonitor.Services.Stock.Services;

/// <summary>
/// Combined FINRA import service that fetches <c>consolidatedShortInterest</c> and
/// <c>regShoDaily</c> through a single provider call per stock.
/// <see cref="BuildRequestAsync"/> queries the database to include only datasets
/// that are missing fresh data, avoiding unnecessary API calls.
/// </summary>
public sealed class FinraShortImportService(
    IStockService StockQuery,
    IProviderAvailabilityService AvailabilityService,
    IExternalDataProvider<ProviderResult<FinraData>> SnapshotProvider,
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
    /// <summary>
    /// FINRA has two independent freshness windows (SI = 14 days, SVR = daily).
    /// Per-stock freshness is fully handled inside <see cref="BuildRequestAsync"/>,
    /// so the bulk pre-filter in <c>SyncAll</c> must not skip any stocks.
    /// </summary>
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

        // SVR is daily — fetch incrementally from the last stored trade date.
        if (freshness.LatestShortVolumeDailyDate is not { } latestSvr || latestSvr < DateTimeProvider.MostRecentTradingDay)
            datasets.Add(new DataSetCall(FinraDataSet.RegShoDaily, Paginate: true, Since: freshness.LatestShortVolumeDailyDate));

        return datasets.Count > 0
            ? ExternalApiRequest.For(symbol, datasets)
            : null;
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
        DateOnly date,
        CancellationToken cancellationToken)
    {
        // ── SI time series ────────────────────────────────────────────────────
        if (data.ShortInterests.Count > 0)
        {
            var existingSiDates = await ShortInterestQuery
                .HasSettlementDates(
                    stockId,
                    data.ShortInterests.Select(x => x.SettlementDate).ToList(),
                    cancellationToken);

            var newSiRecords = existingSiDates.Count == 0
                ? data.ShortInterests
                : data.ShortInterests
                    .Where(s => !existingSiDates.Contains(s.SettlementDate))
                    .ToList();

            if (newSiRecords.Count > 0)
                await ShortInterestRepository.Insert(
                    newSiRecords.Select(s => s.ToEntity(stockId, date)).ToList(),
                    cancellationToken);
        }

        // ── SVR time series ───────────────────────────────────────────────────
        if (data.ShortVolumeDaily.Count > 0)
        {
            var existingSvrDates = await ShortVolumeQuery
                .HasTradeDates(
                    stockId,
                    data.ShortVolumeDaily.Select(r => r.TradeDate).ToList(),
                    cancellationToken);

            var newSvrRecords = existingSvrDates.Count == 0
                ? data.ShortVolumeDaily
                : data.ShortVolumeDaily
                    .Where(r => !existingSvrDates.Contains(r.TradeDate))
                    .ToList();

            if (newSvrRecords.Count > 0)
                await ShortVolumeRepository.Insert(
                    newSvrRecords.Select(r => r.ToEntity(stockId, date)).ToList(),
                    cancellationToken);
        }
    }
}
