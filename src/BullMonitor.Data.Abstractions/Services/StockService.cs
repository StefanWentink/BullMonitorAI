using BullMonitor.Data.Abstractions.Commands;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Data.Abstractions.Models;

namespace BullMonitor.Data.Abstractions.Services;

internal sealed class StockService(
    IEntityQuery<Stock> entityQuery,
    IStockQuery stockQuery)
    : IStockService
{
    public async Task<Stock?> GetBySymbol(string symbol, CancellationToken cancellationToken)
    {
        var command = new QueryCommand<Stock>();
        command.AddCondition(s => s.Symbol == symbol);
        return await entityQuery.Single(command, cancellationToken);
    }

    public async Task<List<Stock>> GetAllActive(CancellationToken cancellationToken)
    {
        var command = new QueryCommand<Stock>();
        command.AddCondition(s => s.IsActive);
        return await entityQuery.Get(command, cancellationToken);
    }

    public Task<List<StockLatestPriceData>> GetAllActiveIncludingLatestPrice(
        CancellationToken cancellationToken)
            => stockQuery.GetAllActiveIncludingLatestPrice(cancellationToken);

    public Task<StockLatestPriceData?> GetIncludingLatestPrice(
        string symbol,
        CancellationToken cancellationToken)
            => stockQuery.GetIncludingLatestPrice(symbol, cancellationToken);
}
