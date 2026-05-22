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

internal sealed class TipRanksRatingImportService(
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
    // Rate limiter enforces 30 req/min regardless of parallelism.
    // With 13 HTTP calls per stock fired concurrently, 4 stocks means ~52 calls
    // queued — the rate limiter serializes actual HTTP execution.
    // Wall-clock benefit: DB writes + parsing overlap with HTTP wait time.
    protected override int MaxDegreeOfParallelism => 4;

    protected override Task<ExternalApiRequest?> BuildRequestAsync(
        int stockId, string symbol, CancellationToken cancellationToken)
        // Base class GetAlreadySyncedAsync already filters out fresh stocks before calling this.
        // No need for per-stock IsFresh DB round-trip — just build the request.
        => Task.FromResult<ExternalApiRequest?>(ExternalApiRequest.For(symbol));

    protected override TipRanksRating ToEntity(TipRanksData data, int stockId, DateOnly date)
        => data.ToRatingEntity(stockId, date);

    protected override bool IsEquivalentSnapshot(TipRanksRating? latest, TipRanksRating incoming)
    {
        if (latest is null) return false;

        return latest.SmartScore == incoming.SmartScore
            && latest.AnalystBuyCount == incoming.AnalystBuyCount
            && latest.AnalystHoldCount == incoming.AnalystHoldCount
            && latest.AnalystSellCount == incoming.AnalystSellCount
            && latest.AnalystPriceTarget == incoming.AnalystPriceTarget
            && latest.BestAnalystBuyCount == incoming.BestAnalystBuyCount
            && latest.BestAnalystHoldCount == incoming.BestAnalystHoldCount
            && latest.BestAnalystSellCount == incoming.BestAnalystSellCount
            && latest.BestAnalystPriceTarget == incoming.BestAnalystPriceTarget
            && latest.AiScore == incoming.AiScore
            && latest.TechnicalScore == incoming.TechnicalScore;
    }

    // Insert real OHLCV bars from TipRanks PriceHistory (sourced from stock-aianalyst payload).
    // Only bars newer than the latest stored price are inserted — no flat snapshot bars.
    protected override async Task AlsoSync(
        TipRanksData data,
        int stockId,
        string symbol,
        DateOnly date,
        CancellationToken cancellationToken)
    {
        var latestPrice = await StockPriceQuery.GetLatestForStock(stockId, cancellationToken);
        var latestStored = latestPrice?.Date;

        // 1. Insert real OHLCV bars from TipRanks historical price data (lags 2-3 days)
        if (data.PriceHistory.Count > 0)
        {
            var newBars = latestStored is null
                ? data.PriceHistory
                : data.PriceHistory.Where(p => p.Date > latestStored).ToList();

            if (newBars.Count > 0)
            {
                var entities = newBars.Select(p => p.ToEntity(stockId)).ToList();
                await StockPriceRepository.Insert(entities, cancellationToken);
                Logger.LogDebug(
                    "Inserted {Count} price bars for {Symbol} from TipRanks history (latest stored: {Date})",
                    entities.Count, symbol, latestStored);
            }
        }

        await TimeSeriesService.SyncAsync(data, stockId, cancellationToken);
    }
}
