using BullMonitor.Common.Enums;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.Abstractions.Services;

internal sealed class StockRatingService(
        IEntityQuery<StockRating> query,
        IStockRatingQuery stockRatingQuery)
    : IStockRatingService
{

    public Task<Dictionary<int, Dictionary<ProviderName, DateTime>>> LatestByStockAndProvider(
        CancellationToken cancellationToken)
        => stockRatingQuery.LatestByStockAndProvider(cancellationToken);

    public Task<StockRating?> GetLatestForStockAndProvider(int stockId, ProviderName providerName, CancellationToken cancellationToken)
        => query.First(
            r => r.StockId == stockId && r.ProviderName == providerName,
            r => r.RatingDate,
            descending: true,
            cancellationToken);

    public Task<StockRating?> GetForStockAndProviderOnDate(
        int stockId,
        ProviderName providerName,
        DateTime date,
        CancellationToken cancellationToken)
        => query.Single(
            r => r.StockId == stockId && r.ProviderName == providerName && r.RatingDate == date,
            cancellationToken);

    public async Task<IReadOnlySet<DateTime>> GetExistingDatesForStockAndProvider(
        int stockId,
        ProviderName providerName,
        IEnumerable<DateTime> dates,
        CancellationToken cancellationToken)
    {
        var dateList = dates.ToList();
        var existing = await query.Get(
            r => r.StockId == stockId && r.ProviderName == providerName && dateList.Contains(r.RatingDate),
            r => r.RatingDate,
            cancellationToken);
        return existing.ToHashSet();
    }
}
