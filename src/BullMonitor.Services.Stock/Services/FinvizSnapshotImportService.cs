using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Finviz;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions.Requests;
using BullMonitor.Services.Stock.Extensions;
using BullMonitor.Services.Stock.Interfaces;
using Microsoft.Extensions.Logging;

namespace BullMonitor.Services.Stock.Services;

internal sealed class FinvizSnapshotImportService(
    IStockService StockQuery,
    IProviderAvailabilityService AvailabilityService,
    IExternalDataProvider<ProviderResult<FinvizSnapshotData>> SnapshotProvider,
    IRatingQueryService<FinvizSnapshot> SnapshotQuery,
    IEntityRepositoryService<FinvizSnapshot> SnapshotRepository,
    IDateTimeProvider DateTimeProvider,
    ILogger<FinvizSnapshotImportService> Logger,
    SyncProgressService SyncProgress)
    : RatingImportServiceBase<FinvizSnapshotData, FinvizSnapshot>(
        StockQuery,
        AvailabilityService,
        SnapshotProvider,
        SnapshotQuery,
        SnapshotRepository,
        DateTimeProvider,
        Logger,
        SyncProgress)
    , IFinvizSnapshotImportService
{
    protected override int MaxDegreeOfParallelism => 6;

    protected override Task<ExternalApiRequest?> BuildRequestAsync(
        int stockId, string symbol, CancellationToken cancellationToken)
        => Task.FromResult<ExternalApiRequest?>(ExternalApiRequest.For(symbol));

    protected override FinvizSnapshot ToEntity(FinvizSnapshotData data, int stockId, DateOnly date)
        => data.ToEntity(stockId, date);

    protected override bool IsEquivalentSnapshot(FinvizSnapshot? latest, FinvizSnapshot incoming)
    {
        if (latest is null) return false;

        // Compare fundamental signals (not price/volume which change daily)
        return latest.PeRatio == incoming.PeRatio
            && latest.ForwardPeRatio == incoming.ForwardPeRatio
            && latest.PegRatio == incoming.PegRatio
            && latest.EpsThisYearGrowth == incoming.EpsThisYearGrowth
            && latest.EpsNextYearGrowth == incoming.EpsNextYearGrowth
            && latest.EpsNext5YearGrowth == incoming.EpsNext5YearGrowth
            && latest.GrossMargin == incoming.GrossMargin
            && latest.OperatingMargin == incoming.OperatingMargin
            && latest.ReturnOnEquity == incoming.ReturnOnEquity
            && latest.DebtToEquity == incoming.DebtToEquity;
    }
}
