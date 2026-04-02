using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Services.Stock.Extensions;
using BullMonitor.Services.Stock.Interfaces;
using Microsoft.Extensions.Logging;

namespace BullMonitor.Services.Stock.Services;

public sealed class TipRanksRatingImportService(
    IStockService StockQuery,
    IProviderAvailabilityService AvailabilityService,
    IExternalDataProvider<ProviderResult<TipRanksData>> SnapshotProvider,
    ISnapshotService<TipRanksRating> SnapshotQuery,
    IEntityRepositoryService<TipRanksRating> SnapshotRepository,
    IStockPriceService StockPriceQuery,
    IEntityRepositoryService<StockPrice> StockPriceRepository,
    IDateTimeProvider DateTimeProvider,
    ILogger<TipRanksRatingImportService> Logger)
    : SnapshotImportServiceBase<TipRanksData, TipRanksSnapshotData, TipRanksRating>(
        StockQuery,
        AvailabilityService,
        SnapshotProvider,
        SnapshotQuery,
        SnapshotRepository,
        DateTimeProvider,
        Logger)
    , ITipRanksRatingImportService
{
    protected override TipRanksRating ToEntity(TipRanksData data, TipRanksSnapshotData snapshot, int stockId, DateTime date)
        => data.ToRatingEntity(stockId, date);

    protected override async Task AlsoSyncOne(
        TipRanksData data,
        int stockId,
        DateTime date,
        CancellationToken cancellationToken)
    {
        if (data.LatestPrice is not null)
        {
            var existingPrice = await StockPriceQuery.GetForStockOnDate(stockId, date, cancellationToken);
            if (existingPrice is null)
            {
                await StockPriceRepository.Insert(data.LatestPrice.ToStockPriceEntity(stockId), cancellationToken);
                Logger.LogDebug(
                    "Saved TipRanks price for stock {StockId}: {Price}",
                    stockId, data.LatestPrice.Close);
            }
        }
    }
}
