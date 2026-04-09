using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;
using BullMonitor.Data.Abstractions.Models;

namespace BullMonitor.Data.Abstractions.Services;

internal sealed class StockService(
    IEntityQuery<Stock> entityQuery,
    IStockQuery stockQuery)
    : IStockService
{
    public Task<Stock?> GetBySymbol(string symbol, CancellationToken cancellationToken)
        => entityQuery.Single(s => s.Symbol == symbol, cancellationToken);

    public Task<List<Stock>> GetAllActive(CancellationToken cancellationToken)
        => entityQuery.Get(s => s.IsActive, cancellationToken);

    public Task<List<StockLatestPriceData>> GetAllActiveIncludingLatestPrice(
        CancellationToken cancellationToken)
            => stockQuery.GetAllActiveIncludingLatestPrice(cancellationToken);

    public Task<StockLatestPriceData?> GetIncludingLatestPrice(
        string symbol,
        CancellationToken cancellationToken)
            => stockQuery.GetIncludingLatestPrice(symbol, cancellationToken);
}
