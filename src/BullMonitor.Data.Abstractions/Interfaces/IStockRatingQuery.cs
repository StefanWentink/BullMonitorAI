using BullMonitor.Common.Enums;

namespace BullMonitor.Data.Abstractions.Interfaces
{
    public interface IStockRatingQuery
    {
        Task<Dictionary<int, Dictionary<ProviderName, DateTime>>> LatestByStockAndProvider(
            CancellationToken cancellationToken);
    }
}
