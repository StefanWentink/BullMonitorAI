using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.EF.Queries;

internal sealed class StockRatingQuery(IEntityQuery<StockRating> query) : IStockRatingQuery
{
    public Task<StockRating?> GetLatestForStockAndSource(int stockId, string sourceCode, CancellationToken cancellationToken)
        => query.First(
            r => r.StockId == stockId && r.RatingSource.Code == sourceCode,
            r => r.RatingDate,
            descending: true,
            cancellationToken);

    public Task<StockRating?> GetForStockSourceOnDate(int stockId, int ratingSourceId, DateTime date, CancellationToken cancellationToken)
        => query.Single(
            r => r.StockId == stockId && r.RatingSourceId == ratingSourceId && r.RatingDate == date,
            cancellationToken);

    public async Task<IReadOnlySet<DateTime>> GetExistingDatesForStockAndSource(int stockId, int ratingSourceId, IEnumerable<DateTime> dates, CancellationToken cancellationToken)
    {
        var dateList = dates.ToList();
        var existing = await query.Get(
            r => r.StockId == stockId && r.RatingSourceId == ratingSourceId && dateList.Contains(r.RatingDate),
            r => r.RatingDate,
            cancellationToken);
        return existing.ToHashSet();
    }
}
