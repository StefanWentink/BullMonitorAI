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
    /// <summary>
    /// FINRA short-interest data is bi-weekly by nature; syncing more often wastes
    /// API quota and produces no new data.  Skip any stock whose last sync is within 14 days.
    /// </summary>
    protected override DateOnly MinFreshDate => DateTimeProvider.Today.AddDays(-14);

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
        if (data.ShortInterests.Count == 0)
            return;

        var existingSettlementDates = await SnapshotQuery
            .HasSettlementDates(
                stockId,
                data.ShortInterests.Select(x => x.SettlementDate).ToList(),
                cancellationToken);

        var newRecords = existingSettlementDates.Count == 0
            ? data.ShortInterests
            : data.ShortInterests
                .Where(s => !existingSettlementDates.Contains(s.SettlementDate))
                .ToList();

        if (newRecords.Count > 0)
            await SnapshotRepository.Insert(
                newRecords.Select(s => s.ToEntity(stockId, date)).ToList(),
                cancellationToken);
    }
}
