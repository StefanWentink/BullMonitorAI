using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions.Requests;
using BullMonitor.Mine.Abstractions.TipRanks;
using BullMonitor.Services.Stock.Extensions;
using BullMonitor.Services.Stock.Interfaces;
using Microsoft.Extensions.Logging;

namespace BullMonitor.Services.Stock.Services;

public sealed class TipRanksRatingImportService(
    IStockService StockQuery,
    IProviderAvailabilityService AvailabilityService,
    IExternalDataProvider<ProviderResult<TipRanksData>> SnapshotProvider,
    IRatingQueryService<TipRanksRating> SnapshotQuery,
    IEntityRepositoryService<TipRanksRating> SnapshotRepository,
    IStockPriceService StockPriceQuery,
    IEntityRepositoryService<StockPrice> StockPriceRepository,
    ITipRanksTimeSeriesService TimeSeriesService,
    IDateTimeProvider DateTimeProvider,
    ILogger<TipRanksRatingImportService> Logger,
    SyncProgressService SyncProgress)
    : RatingImportServiceBase<TipRanksData, TipRanksRating>(
        StockQuery,
        AvailabilityService,
        SnapshotProvider,
        SnapshotQuery,
        SnapshotRepository,
        DateTimeProvider,
        Logger,
        SyncProgress)
    , ITipRanksRatingImportService
{
    protected override async Task<ExternalApiRequest?> BuildRequestAsync(
        int stockId, string symbol, CancellationToken cancellationToken)
        => await IsFresh(stockId, cancellationToken) ? null : ExternalApiRequest.For(symbol);

    protected override TipRanksRating ToEntity(TipRanksData data, int stockId, DateOnly date)
        => data.ToRatingEntity(stockId, date);

    // TipRanks supplies a single-session close + volume (Open/High/Low all equal Close).
    // It is used as the volume source when no Yahoo price has been recorded yet for today.
    protected override async Task AlsoSync(
        TipRanksData data,
        int stockId,
        DateOnly date,
        CancellationToken cancellationToken)
    {
        if (data.LatestPrice is not null)
        {
            var existingPrice = await StockPriceQuery.GetForStockOnDate(stockId, date, cancellationToken);
            if (existingPrice is null)
            {
                await StockPriceRepository.Insert(data.LatestPrice.ToEntity(stockId), cancellationToken);
                Logger.LogDebug(
                    "Saved TipRanks price for stock {StockId}: close={Price} volume={Volume}",
                    stockId, data.LatestPrice.Close, data.LatestPrice.Volume);
            }
        }

        await TimeSeriesService.SyncAsync(data, stockId, cancellationToken);
    }
}
