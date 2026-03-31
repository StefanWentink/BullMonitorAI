using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.EF.Queries;

internal sealed class ZacksSnapshotQuery(IEntityQuery<ZacksSnapshot> query)
    : ISnapshotQuery<ZacksSnapshot>
{
    public async Task<bool> HasSnapshotOnOrAfter(int stockId, DateTime date, CancellationToken cancellationToken)
        => await query.Count(
            s => s.StockId == stockId && s.SyncDate >= date,
            cancellationToken) > 0;
}
