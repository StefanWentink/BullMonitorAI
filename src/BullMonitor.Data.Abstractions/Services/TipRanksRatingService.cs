using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.Abstractions.Services;

internal sealed class TipRanksRatingService(IEntityQuery<TipRanksRating> query)
    : ISnapshotService<TipRanksRating>
{
    public async Task<bool> HasSnapshotOnOrAfter(int stockId, DateTime date, CancellationToken cancellationToken)
        => await query.Count(
            s => s.StockId == stockId && s.RatingDate >= date,
            cancellationToken) > 0;
}
