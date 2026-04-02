using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.Abstractions.Services;

internal sealed class StockService(IEntityQueryService<Stock> query) : IStockService
{
    public Task<Stock?> GetBySymbol(string symbol, CancellationToken cancellationToken)
        => query.Single(s => s.Symbol == symbol, cancellationToken);

    public async Task<IReadOnlyList<Stock>> GetAllActive(CancellationToken cancellationToken)
        => await query.Get(s => s.IsActive, cancellationToken);
}
