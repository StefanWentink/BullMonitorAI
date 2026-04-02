using BullMonitor.Common.Enums;
using BullMonitor.Data.Abstractions.Entities;

namespace BullMonitor.Data.Abstractions.Interfaces;

public interface IStockRatingService
{
    Task<Dictionary<int, Dictionary<ProviderName, DateTime>>> LatestByStockAndProvider(
        CancellationToken cancellationToken);

    Task<StockRating?> GetLatestForStockAndProvider(
        int stockId,
        ProviderName providerName,
        CancellationToken cancellationToken);

    Task<StockRating?> GetForStockAndProviderOnDate(
        int stockId,
        ProviderName providerName,
        DateTime date,
        CancellationToken cancellationToken);

    Task<IReadOnlySet<DateTime>> GetExistingDatesForStockAndProvider(
        int stockId,
        ProviderName providerName,
        IEnumerable<DateTime> dates,
        CancellationToken cancellationToken);
}

