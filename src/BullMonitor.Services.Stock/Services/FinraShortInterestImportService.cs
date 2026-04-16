using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Finra;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Services.Stock.Extensions;
using BullMonitor.Services.Stock.Interfaces;
using Microsoft.Extensions.Logging;

namespace BullMonitor.Services.Stock.Services;

public sealed class FinraShortInterestImportService(
    IStockService StockQuery,
    IProviderAvailabilityService AvailabilityService,
    IExternalDataProvider<ProviderResult<FinraData>> SnapshotProvider,
    IFinraShortInterestQueryService SnapshotQuery,
    IEntityRepositoryService<FinraShortInterest> SnapshotRepository,
    IFinraThresholdListQueryService ThresholdListQuery,
    IEntityRepositoryService<FinraThresholdList> ThresholdListRepository,
    IDateTimeProvider DateTimeProvider,
    ILogger<FinraShortInterestImportService> Logger,
    SyncProgressService SyncProgress)
    : RatingImportServiceBase<FinraData, FinraShortInterest>(
        StockQuery,
        AvailabilityService,
        SnapshotProvider,
        SnapshotQuery,
        SnapshotRepository,
        DateTimeProvider,
        Logger,
        SyncProgress)
    , IFinraShortInterestImportService
{
    protected override FinraShortInterest ToEntity(FinraData data, int stockId, DateOnly date)
        => data.ShortInterests
            .OrderByDescending(r => r.SettlementDate)
            .First()
            .ToEntity(stockId, date);

    protected override async Task AlsoSync(
        FinraData data,
        int stockId,
        DateOnly date,
        CancellationToken cancellationToken)
    {
        var siList = new List<FinraShortInterest>();
        var tlList = new List<FinraThresholdList>();

        foreach (var si in data.ShortInterests)
        {
            if (!await SnapshotQuery.HasSettlementDate(stockId, si.SettlementDate, cancellationToken))
                siList.Add(si.ToEntity(stockId, date));
        }

        if (siList.Count > 0)
        {
            await SnapshotRepository.Insert(siList, cancellationToken);
        }

        foreach (var tl in data.ThresholdLists)
        {
            if (!await ThresholdListQuery.HasTradeDate(stockId, tl.TradeDate, cancellationToken))
                tlList.Add(tl.ToEntity(stockId, date));
        }

        if (tlList.Count > 0)
        {
            await ThresholdListRepository.Insert(tlList, cancellationToken);
        }
    }
}
