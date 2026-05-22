using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions.Requests;
using BullMonitor.Mine.Abstractions.Zacks;
using BullMonitor.Services.Stock.Extensions;
using BullMonitor.Services.Stock.Interfaces;
using Microsoft.Extensions.Logging;

namespace BullMonitor.Services.Stock.Services;

internal sealed class ZacksRatingImportService(
    IStockService StockQuery,
    IProviderAvailabilityService AvailabilityService,
    IExternalDataProvider<ProviderResult<ZacksData>> SnapshotProvider,
    IRatingQueryService<ZacksRating> SnapshotQuery,
    IEntityRepositoryService<ZacksRating> SnapshotRepository,
    IDateTimeProvider DateTimeProvider,
    ILogger<ZacksRatingImportService> Logger,
    SyncProgressService SyncProgress)
    : RatingImportServiceBase<ZacksData, ZacksRating>(
        StockQuery,
        AvailabilityService,
        SnapshotProvider,
        SnapshotQuery,
        SnapshotRepository,
        DateTimeProvider,
        Logger,
        SyncProgress)
    , IZacksSnapshotImportService
{
    protected override int MaxDegreeOfParallelism => 8;

    // Zacks data (rank, EPS estimates) changes daily — sync once per calendar day,
    // not once per trading day. Using Today instead of MostRecentTradingDay ensures
    // a new snapshot is fetched even when the trading day hasn't advanced yet
    // (e.g. syncing on Saturday still has Friday as MostRecentTradingDay, but we
    // want a fresh row every day the sync runs).
    protected override DateOnly MinFreshDate => DateTimeProvider.MostRecentTradingDayAfterTwo;

    protected override Task<ExternalApiRequest?> BuildRequestAsync(
        int stockId, string symbol, CancellationToken cancellationToken)
        // Base class GetAlreadySyncedAsync already filters out fresh stocks before calling this.
        // No need for per-stock IsFresh DB round-trip — just build the request.
        => Task.FromResult<ExternalApiRequest?>(ExternalApiRequest.For(symbol));

    protected override ZacksRating ToEntity(ZacksData data, int stockId, DateOnly date)
        => data.ToEntity(stockId, date);

    protected override bool IsEquivalentSnapshot(ZacksRating? latest, ZacksRating incoming)
    {
        if (latest is null) return false;

        return latest.ZacksRank == incoming.ZacksRank
            && latest.EpsCurrentYearEstimate == incoming.EpsCurrentYearEstimate
            && latest.EpsNextYearEstimate == incoming.EpsNextYearEstimate
            && latest.EpsLatestSurprise == incoming.EpsLatestSurprise
            && latest.NextEarningsDate == incoming.NextEarningsDate
            && latest.ForwardPeRatio == incoming.ForwardPeRatio
            && latest.DividendYield == incoming.DividendYield;
    }
}
