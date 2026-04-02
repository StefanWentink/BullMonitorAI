using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.Abstractions.Services;

internal sealed class ZacksSnapshotService(IEntityQuery<ZacksSnapshot> query)
    : ISnapshotService<ZacksSnapshot>
{
    public async Task<bool> HasSnapshotOnOrAfter(int stockId, DateTime date, CancellationToken cancellationToken)
        => await query.Count(
            s => s.StockId == stockId && s.SyncDate >= date,
            cancellationToken) > 0;
}
