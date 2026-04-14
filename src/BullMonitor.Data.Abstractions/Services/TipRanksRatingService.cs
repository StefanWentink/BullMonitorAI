using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.Abstractions.Services;

internal sealed class TipRanksRatingService(IEntityQuery<TipRanksRating> query)
    : IRatingQueryService<TipRanksRating>
{
    public async Task<bool> HasRatingOnOrAfter(int stockId, DateOnly date, CancellationToken cancellationToken)
        => await query.Count(
            s => s.StockId == stockId && s.RatingDate >= date,
            cancellationToken) > 0;
}
