using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Services.Stock.Extensions;
using BullMonitor.Services.Stock.Interfaces;
using Microsoft.Extensions.Logging;

namespace BullMonitor.Services.Stock.Services;

public sealed class ZacksSnapshotImportService(
    IStockService StockQuery,
    IProviderAvailabilityService AvailabilityService,
    IExternalDataProvider<ProviderResult<ZacksData>> SnapshotProvider,
    ISnapshotService<ZacksSnapshot> SnapshotQuery,
    IEntityRepositoryService<ZacksSnapshot> SnapshotRepository,
    IStockPriceService StockPriceQuery,
    IEntityRepositoryService<StockPrice> StockPriceRepository,
    IDateTimeProvider DateTimeProvider,
    ILogger<ZacksSnapshotImportService> Logger)
    : SnapshotImportServiceBase<ZacksData, ZacksSnapshotData, ZacksSnapshot>(
        StockQuery,
        AvailabilityService,
        SnapshotProvider,
        SnapshotQuery,
        SnapshotRepository,
        DateTimeProvider,
        Logger)
    , IZacksSnapshotImportService
{
    protected override ZacksSnapshot ToEntity(ZacksData data, ZacksSnapshotData snapshot, int stockId, DateTime date)
        => snapshot.ToEntity(stockId, date);

    protected override async Task AlsoSyncOne(
        ZacksData data,
        int stockId,
        DateTime date,
        CancellationToken cancellationToken)
    {
        foreach (var price in data.PriceHistory)
        {
            var existing = await StockPriceQuery.GetForStockOnDate(stockId, price.Date, cancellationToken);
            if (existing is null)
                await StockPriceRepository.Insert(price.ToEntity(stockId), cancellationToken);
        }

        Logger.LogDebug(
            "Synced {Count} Zacks price points for stock {StockId}",
            data.PriceHistory.Count, stockId);
    }
}
