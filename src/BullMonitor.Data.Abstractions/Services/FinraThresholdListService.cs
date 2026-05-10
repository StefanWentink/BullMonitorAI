using BullMonitor.Data.Abstractions.Commands;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.Abstractions.Services;

internal sealed class FinraThresholdListService(IEntityQuery<FinraThresholdList> Query)
    : IFinraThresholdListQueryService
{
    public async Task<DateOnly?> GetLatestTradeDate(CancellationToken cancellationToken)
    {
        var command = new QueryCommand<FinraThresholdList>();
        command.AddOrder(true, r => r.Date);
        var latest = await Query.First(command, cancellationToken);
        return latest?.Date;
    }

    public async Task<bool> HasTradeDate(int stockId, DateOnly tradeDate, CancellationToken cancellationToken)
        => await Query
            .Count(
                r => r.StockId == stockId && r.Date == tradeDate,
                cancellationToken) > 0;

    public async Task<List<DateOnly>> HasTradeDates(
        int stockId,
        ICollection<DateOnly> tradeDates,
        CancellationToken cancellationToken)
    {
        var command = new QueryCommand<FinraThresholdList, DateOnly>
        {
            Projection = r => r.Date
        };
        command.AddCondition(r => r.StockId == stockId && tradeDates.Contains(r.Date));
        return await Query.Get(command, cancellationToken);
    }
}
