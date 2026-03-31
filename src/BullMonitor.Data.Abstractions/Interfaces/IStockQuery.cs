using BullMonitor.Data.Abstractions.Entities;

namespace BullMonitor.Data.Abstractions.Interfaces;

public interface IStockQuery
{
    Task<Stock?> GetBySymbol(string symbol, CancellationToken cancellationToken);
    Task<IReadOnlyList<Stock>> GetAllActive(CancellationToken cancellationToken);
}
