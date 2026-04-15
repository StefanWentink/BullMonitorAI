using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.Abstractions.Services;

internal sealed class FinraThresholdListService(IEntityQuery<FinraThresholdList> Query)
    : IFinraThresholdListQueryService
{
    public async Task<DateOnly?> GetLatestTradeDate(CancellationToken cancellationToken)
    {
        var latest = await Query.First(
            condition: null,
            orderBy: r => r.TradeDate,
            descending: true,
            cancellationToken);

        return latest?.TradeDate;
    }

    public async Task<bool> HasTradeDate(int stockId, DateOnly tradeDate, CancellationToken cancellationToken)
        => await Query.Count(
            r => r.StockId == stockId && r.TradeDate == tradeDate,
            cancellationToken) > 0;
}
