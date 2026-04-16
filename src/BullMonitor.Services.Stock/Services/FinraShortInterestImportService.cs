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
        if (data.ShortInterests.Count > 0)
        {
            var existingSettlementDates = await SnapshotQuery
                .HasSettlementDates(
                    stockId,
                    data.ShortInterests.Select(x => x.SettlementDate).ToList(),
                    cancellationToken);

            var shortInterests = existingSettlementDates.Count == 0
                ? data.ShortInterests
                : data.ShortInterests
                    .Where(s => !existingSettlementDates.Contains(s.SettlementDate))
                    .ToList();

            if (shortInterests.Count > 0)
            {
                var shortInterestEntities = shortInterests
                    .Select(s => s.ToEntity(stockId, date))
                    .ToList();

                await SnapshotRepository
                    .Insert(
                        shortInterestEntities,
                        cancellationToken);
            }
        }

        if (data.ThresholdLists.Count > 0)
        {
            var existingTradeDates = await ThresholdListQuery
                .HasTradeDates(
                    stockId,
                    [.. data.ThresholdLists.Select(x => x.TradeDate)],
                    cancellationToken);

            var threshHolds = existingTradeDates.Count == 0
                ? data.ThresholdLists
                : data.ThresholdLists
                    .Where(s => !existingTradeDates.Contains(s.TradeDate))
                    .ToList();

            if (threshHolds.Count > 0)
            {
                var threshHoldEntities = threshHolds
                    .Select(s => s.ToEntity(stockId, date))
                    .ToList();

                await ThresholdListRepository
                    .Insert(
                        threshHoldEntities,
                        cancellationToken);
            }
        }
    }
}
