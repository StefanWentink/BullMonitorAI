using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.Abstractions.Services;

internal sealed class FinvizSnapshotService(IEntityQuery<FinvizSnapshot> query)
    : IRatingQueryService<FinvizSnapshot>
{
    public async Task<bool> HasRatingOnOrAfter(int stockId, DateOnly date, CancellationToken cancellationToken)
        => await query.Count(
            s => s.StockId == stockId && s.Date >= date,
            cancellationToken) > 0;

    public async Task<HashSet<int>> GetStockIdsWithRatingOnOrAfter(DateOnly date, CancellationToken cancellationToken)
        => [.. await query.Get(s => s.Date >= date, s => s.StockId, cancellationToken)];
}
