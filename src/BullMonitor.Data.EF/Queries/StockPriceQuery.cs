using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.EF.Queries;

internal sealed class StockPriceQuery(IEntityQuery<StockPrice> query) : IStockPriceQuery
{
    public Task<StockPrice?> GetLatestForStock(int stockId, CancellationToken cancellationToken)
        => query.First(
            p => p.StockId == stockId,
            p => p.Date,
            descending: true,
            cancellationToken);

    public Task<StockPrice?> GetForStockOnDate(int stockId, DateTime date, CancellationToken cancellationToken)
        => query.Single(
            p => p.StockId == stockId && p.Date == date,
            cancellationToken);
}
