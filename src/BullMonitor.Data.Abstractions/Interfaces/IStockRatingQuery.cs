using BullMonitor.Data.Abstractions.Entities;

namespace BullMonitor.Data.Abstractions.Interfaces;

public interface IStockRatingQuery
{
    Task<StockRating?> GetLatestForStockAndSource(int stockId, string sourceCode, CancellationToken cancellationToken);
    Task<StockRating?> GetForStockSourceOnDate(int stockId, int ratingSourceId, DateTime date, CancellationToken cancellationToken);
    Task<IReadOnlySet<DateTime>> GetExistingDatesForStockAndSource(int stockId, int ratingSourceId, IEnumerable<DateTime> dates, CancellationToken cancellationToken);
}

