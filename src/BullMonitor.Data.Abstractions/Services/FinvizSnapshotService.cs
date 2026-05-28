using BullMonitor.Data.Abstractions.Commands;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.Abstractions.Services;

internal sealed class FinvizSnapshotService(IEntityQuery<FinvizSnapshot> query)
    : IRatingQueryService<FinvizSnapshot>
{
    public async Task<bool> HasRatingOnOrAfter(int stockId, DateOnly date, CancellationToken cancellationToken)
        => await query.Count(
            s => s.StockId == stockId && (s.Date >= date || s.LastCheckedOn >= date),
            cancellationToken) > 0;

    public async Task<HashSet<int>> GetStockIdsWithRatingOnOrAfter(DateOnly date, CancellationToken cancellationToken)
    {
        var command = new QueryCommand<FinvizSnapshot, int>
        {
            Projection = s => s.StockId
        };
        command.AddCondition(s => s.Date >= date || s.LastCheckedOn >= date);
        return [.. await query.Get(command, cancellationToken)];
    }

    public async Task<FinvizSnapshot?> GetLatestAsync(int stockId, CancellationToken cancellationToken)
    {
        var command = new QueryCommand<FinvizSnapshot>();
        command.AddCondition(s => s.StockId == stockId);
        command.AddOrder(true, s => s.Date);
        return await query.First(command, cancellationToken);
    }
}
