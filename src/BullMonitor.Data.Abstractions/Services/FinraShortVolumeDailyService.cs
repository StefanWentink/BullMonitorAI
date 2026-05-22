using BullMonitor.Data.Abstractions.Commands;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.Abstractions.Services;

internal sealed class FinraShortVolumeDailyService(IEntityQuery<FinraShortVolumeDaily> Query)
    : IFinraShortVolumeDailyQueryService
{
    public async Task<bool> HasRatingOnOrAfter(int stockId, DateOnly date, CancellationToken cancellationToken)
        => await Query.Count(
            s => s.StockId == stockId && s.SyncDate >= date,
            cancellationToken) > 0;

    public async Task<HashSet<int>> GetStockIdsWithRatingOnOrAfter(DateOnly date, CancellationToken cancellationToken)
    {
        var command = new QueryCommand<FinraShortVolumeDaily, int>
        {
            Projection = s => s.StockId
        };
        command.AddCondition(s => s.SyncDate >= date);
        return [.. await Query.Get(command, cancellationToken)];
    }

    public async Task<List<DateOnly>> HasTradeDates(
        int stockId,
        ICollection<DateOnly> tradeDates,
        CancellationToken cancellationToken)
    {
        var command = new QueryCommand<FinraShortVolumeDaily, DateOnly>
        {
            Projection = r => r.Date
        };
        command.AddCondition(r => r.StockId == stockId && tradeDates.Contains(r.Date));
        return await Query.Get(command, cancellationToken);
    }

    public async Task<FinraShortVolumeDaily?> GetLatestAsync(int stockId, CancellationToken cancellationToken)
    {
        var command = new QueryCommand<FinraShortVolumeDaily>();
        command.AddCondition(r => r.StockId == stockId);
        command.AddOrder(true, r => r.SyncDate);
        return await Query.First(command, cancellationToken);
    }
}
