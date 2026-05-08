using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions.Requests;
using BullMonitor.Mine.Abstractions.YahooFinance;
using BullMonitor.Services.Stock.Extensions;
using BullMonitor.Services.Stock.Interfaces;
using Microsoft.Extensions.Logging;

namespace BullMonitor.Services.Stock.Services;

internal sealed class YahooRatingImportService(
    IStockService StockQuery,
    IProviderAvailabilityService AvailabilityService,
    IExternalDataProvider<ProviderResult<YahooFinanceData>> SnapshotProvider,
    IRatingQueryService<YahooRating> SnapshotQuery,
    IEntityRepositoryService<YahooRating> SnapshotRepository,
    IStockPriceService StockPriceQuery,
    IEntityRepositoryService<StockPrice> StockPriceRepository,
    IDateTimeProvider DateTimeProvider,
    ILogger<YahooRatingImportService> Logger,
    SyncProgressService SyncProgress)
    : RatingImportServiceBase<YahooFinanceData, YahooRating>(
        StockQuery,
        AvailabilityService,
        SnapshotProvider,
        SnapshotQuery,
        SnapshotRepository,
        DateTimeProvider,
        Logger,
        SyncProgress)
    , IYahooFinanceSnapshotImportService
{
    protected override async Task<ExternalApiRequest?> BuildRequestAsync(
        int stockId, string symbol, CancellationToken cancellationToken)
        => await IsFresh(stockId, cancellationToken) ? null : ExternalApiRequest.For(symbol);

    protected override YahooRating ToEntity(YahooFinanceData data, int stockId, DateOnly date)
        => data.ToEntity(stockId, date);

    protected override async Task AlsoSync(
        YahooFinanceData data,
        int stockId,
        string symbol,
        DateOnly date,
        CancellationToken cancellationToken)
    {
        // Insert real OHLCV chart history first so the proper data takes precedence
        // over the flat RegularMarketPrice snapshot in LatestPrice.
        foreach (var price in data.PriceHistory)
        {
            var existing = await StockPriceQuery.GetForStockOnDate(stockId, price.Date, cancellationToken);
            if (existing is null)
                await StockPriceRepository.Insert(price.ToEntity(stockId), cancellationToken);
        }

        // Only fall back to LatestPrice (intraday meta snapshot) if today's chart bar
        // is not yet available — e.g. during a live trading session.
        if (data.LatestPrice is not null)
        {
            var existing = await StockPriceQuery.GetForStockOnDate(stockId, date, cancellationToken);
            if (existing is null)
            {
                await StockPriceRepository.Insert(data.LatestPrice.ToEntity(stockId), cancellationToken);
                Logger.LogDebug("Saved Yahoo Finance fallback price for stock {StockId}: {Price}", stockId, data.LatestPrice.Close);
            }
        }
    }
}
