using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Services.Stock.Extensions;
using BullMonitor.Services.Stock.Interfaces;
using Microsoft.Extensions.Logging;

namespace BullMonitor.Services.Stock.Services;

public sealed class TipRanksSnapshotImportService(
    IStockQuery StockQuery,
    IProviderAvailabilityService AvailabilityService,
    IExternalDataProvider<TipRanksSnapshotData> SnapshotProvider,
    ISnapshotQuery<TipRanksSnapshot> SnapshotQuery,
    IEntityRepositoryService<TipRanksSnapshot> SnapshotRepository,
    IStockPriceQuery StockPriceQuery,
    IEntityRepositoryService<StockPrice> StockPriceRepository,
    IDateTimeProvider DateTimeProvider,
    ILogger<TipRanksSnapshotImportService> Logger)
    : SnapshotImportServiceBase<TipRanksSnapshotData, TipRanksSnapshot>(
        StockQuery,
        AvailabilityService,
        SnapshotProvider,
        SnapshotQuery,
        SnapshotRepository,
        DateTimeProvider,
        Logger)
    , ITipRanksSnapshotImportService
{
    protected override TipRanksSnapshot ToEntity(TipRanksSnapshotData value, int stockId, DateTime date)
        => value.ToEntity(stockId, date);


    protected override async Task AlsoSyncOne(
        TipRanksSnapshotData external,
        int stockId,
        DateTime date,
        CancellationToken cancellationToken)
    {
        if (external.CurrentPrice is not null)
        {
            var existingPrice = await StockPriceQuery.GetForStockOnDate(stockId, date, cancellationToken);

            if (existingPrice is null)
            {
                await StockPriceRepository.Insert(external.ToStockPriceEntity(stockId, date), cancellationToken);

                Logger.LogDebug(
                    "Saved TipRanks price for {Symbol}: {Price} (volume {Volume})",
                    external.Symbol, external.CurrentPrice, external.CurrentVolume);
            }
        }
    }
}
