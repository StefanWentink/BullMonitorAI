using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Services.Stock.Extensions;
using BullMonitor.Services.Stock.Interfaces;
using Microsoft.Extensions.Logging;

namespace BullMonitor.Services.Stock.Services;

public sealed class ZacksSnapshotImportService(
    IStockQuery StockQuery,
    IProviderAvailabilityService AvailabilityService,
    IExternalDataProvider<ZacksSnapshotData> SnapshotProvider,
    ISnapshotQuery<ZacksSnapshot> SnapshotQuery,
    IEntityRepositoryService<ZacksSnapshot> SnapshotRepository,
    IDateTimeProvider DateTimeProvider,
    ILogger<ZacksSnapshotImportService> Logger)
    : SnapshotImportServiceBase<ZacksSnapshotData, ZacksSnapshot>(
        StockQuery,
        AvailabilityService,
        SnapshotProvider,
        SnapshotQuery,
        SnapshotRepository,
        DateTimeProvider,
        Logger)
    , IZacksSnapshotImportService
{
    protected override ZacksSnapshot ToEntity(ZacksSnapshotData value, int stockId, DateTime date)
        => value.ToEntity(stockId, date);
}
