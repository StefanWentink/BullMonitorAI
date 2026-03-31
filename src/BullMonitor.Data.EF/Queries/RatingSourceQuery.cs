using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.EF.Queries;

internal sealed class RatingSourceQuery(IEntityQueryService<RatingSource> query) : IRatingSourceQuery
{
    public Task<RatingSource?> GetByCode(string code, CancellationToken cancellationToken)
        => query.Single(rs => rs.Code == code, cancellationToken);
}
