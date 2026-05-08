using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Fmp;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions.Requests;
using BullMonitor.Services.Stock.Extensions;
using BullMonitor.Services.Stock.Interfaces;
using Microsoft.Extensions.Logging;

namespace BullMonitor.Services.Stock.Services;

internal sealed class FmpRatingImportService(
    IStockService StockQuery,
    IProviderAvailabilityService AvailabilityService,
    IExternalDataProvider<ProviderResult<FmpData>> SnapshotProvider,
    IRatingQueryService<FmpRating> SnapshotQuery,
    IEntityRepositoryService<FmpRating> SnapshotRepository,
    IDateTimeProvider DateTimeProvider,
    ILogger<FmpRatingImportService> Logger,
    SyncProgressService SyncProgress)
    : RatingImportServiceBase<FmpData, FmpRating>(
        StockQuery,
        AvailabilityService,
        SnapshotProvider,
        SnapshotQuery,
        SnapshotRepository,
        DateTimeProvider,
        Logger,
        SyncProgress)
    , IFmpSnapshotImportService
{
    protected override async Task<ExternalApiRequest?> BuildRequestAsync(
        int stockId, string symbol, CancellationToken cancellationToken)
        => await IsFresh(stockId, cancellationToken) ? null : ExternalApiRequest.For(symbol);

    protected override FmpRating ToEntity(FmpData data, int stockId, DateOnly date)
        => data.ToEntity(stockId, date);
}
