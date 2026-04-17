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

public sealed class FinraShortVolumeDailyImportService(
    IStockService StockQuery,
    IProviderAvailabilityService AvailabilityService,
    IExternalDataProvider<ProviderResult<FinraShortVolumeResult>> SnapshotProvider,
    IFinraShortVolumeDailyQueryService SnapshotQuery,
    IEntityRepositoryService<FinraShortVolumeDaily> SnapshotRepository,
    IDateTimeProvider DateTimeProvider,
    ILogger<FinraShortVolumeDailyImportService> Logger,
    SyncProgressService SyncProgress)
    : RatingImportServiceBase<FinraShortVolumeResult, FinraShortVolumeDaily>(
        StockQuery,
        AvailabilityService,
        SnapshotProvider,
        SnapshotQuery,
        SnapshotRepository,
        DateTimeProvider,
        Logger,
        SyncProgress)
    , IFinraShortVolumeDailyImportService
{
    // Sync daily — no grace period; a stock synced today is considered fresh.
    // The base class default (MostRecentTradingDay) is used.

    protected override FinraShortVolumeDaily ToEntity(FinraShortVolumeResult data, int stockId, DateOnly date)
        => data.Records
            .OrderByDescending(r => r.TradeDate)
            .First()
            .ToEntity(stockId, date);

    protected override async Task AlsoSync(
        FinraShortVolumeResult data,
        int stockId,
        DateOnly date,
        CancellationToken cancellationToken)
    {
        if (data.Records.Count == 0)
            return;

        var existingDates = await SnapshotQuery
            .HasTradeDates(
                stockId,
                data.Records.Select(r => r.TradeDate).ToList(),
                cancellationToken);

        var newRecords = existingDates.Count == 0
            ? data.Records
            : data.Records
                .Where(r => !existingDates.Contains(r.TradeDate))
                .ToList();

        if (newRecords.Count > 0)
            await SnapshotRepository.Insert(
                newRecords.Select(r => r.ToEntity(stockId, date)).ToList(),
                cancellationToken);
    }
}
