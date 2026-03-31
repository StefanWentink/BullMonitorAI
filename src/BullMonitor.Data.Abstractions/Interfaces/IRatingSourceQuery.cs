using BullMonitor.Data.Abstractions.Entities;

namespace BullMonitor.Data.Abstractions.Interfaces;

public interface IRatingSourceQuery
{
    Task<RatingSource?> GetByCode(string code, CancellationToken cancellationToken);
}
