using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Fmp;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Services.Stock.Extensions;
using BullMonitor.Services.Stock.Interfaces;
using Microsoft.Extensions.Logging;

namespace BullMonitor.Services.Stock.Services;

public sealed class FmpRatingImportService(
    IStockService StockQuery,
    IProviderAvailabilityService AvailabilityService,
    IExternalDataProvider<ProviderResult<FmpData>> SnapshotProvider,
    IRatingQueryService<FmpRating> SnapshotQuery,
    IEntityRepositoryService<FmpRating> SnapshotRepository,
    IStockPriceService StockPriceQuery,
    IEntityRepositoryService<StockPrice> StockPriceRepository,
    IDateTimeProvider DateTimeProvider,
    ILogger<FmpRatingImportService> Logger)
    : RatingImportServiceBase<FmpData, FmpRating>(
        StockQuery,
        AvailabilityService,
        SnapshotProvider,
        SnapshotQuery,
        SnapshotRepository,
        DateTimeProvider,
        Logger)
    , IFmpSnapshotImportService
{
    protected override FmpRating ToEntity(FmpData data, int stockId, DateTime date)
        => data.ToEntity(stockId, date);

    protected override async Task AlsoSyncOne(
        FmpData data,
        int stockId,
        DateTime date,
        CancellationToken cancellationToken)
    {
        if (data.LatestPrice is not null)
        {
            var existing = await StockPriceQuery.GetForStockOnDate(stockId, date, cancellationToken);
            if (existing is null)
            {
                await StockPriceRepository.Insert(data.LatestPrice.ToStockPriceEntity(stockId), cancellationToken);
                Logger.LogDebug("Saved FMP price for stock {StockId}: {Price}", stockId, data.LatestPrice.Close);
            }
        }

        foreach (var price in data.PriceHistory)
        {
            var existing = await StockPriceQuery.GetForStockOnDate(stockId, price.Date, cancellationToken);
            if (existing is null)
                await StockPriceRepository.Insert(price.ToStockPriceEntity(stockId), cancellationToken);
        }
    }
}
