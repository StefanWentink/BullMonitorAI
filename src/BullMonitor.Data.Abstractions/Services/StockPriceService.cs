using BullMonitor.Data.Abstractions.Commands;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.Abstractions.Services;

internal sealed class StockPriceService(IEntityQuery<StockPrice> query) : IStockPriceService
{
    public async Task<StockPrice?> GetLatestForStock(int stockId, CancellationToken cancellationToken)
    {
        var command = new QueryCommand<StockPrice>();
        command.AddCondition(p => p.StockId == stockId);
        command.AddOrder(true, p => p.Date);
        return await query.First(command, cancellationToken);
    }

    public async Task<StockPrice?> GetForStockOnDate(int stockId, DateOnly date, CancellationToken cancellationToken)
    {
        var command = new QueryCommand<StockPrice>();
        command.AddCondition(p => p.StockId == stockId && p.Date == date);
        return await query.Single(command, cancellationToken);
    }

    public async Task<List<StockPrice>> GetRecentForStock(int stockId, int maxCount, CancellationToken cancellationToken)
    {
        var command = new QueryCommand<StockPrice> { Take = maxCount };
        command.AddCondition(p => p.StockId == stockId);
        command.AddOrder(true, p => p.Date);
        return await query.Get(command, cancellationToken);
    }

    public async Task<List<StockPrice>> GetRecentBySymbol(string symbol, int maxCount, CancellationToken cancellationToken)
    {
        var command = new QueryCommand<StockPrice> { Take = maxCount };
        command.AddCondition(p => p.Stock.Symbol == symbol);
        command.AddOrder(true, p => p.Date);
        return await query.Get(command, cancellationToken);
    }
}
