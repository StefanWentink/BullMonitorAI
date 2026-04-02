using BullMonitor.Common.Enums;
using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.EF.Queries
{
    internal class StockRatingQuery(IFactory<BullMonitorDbContext> dbContextFactory)
        : IStockRatingQuery
    {
        public async Task<Dictionary<int, Dictionary<ProviderName, DateTime>>> LatestByStockAndProvider(
            CancellationToken cancellationToken)
        {
            var context = await dbContextFactory.Create(cancellationToken);

            return context
                .StockRatings
                .GroupBy(stockRating => stockRating.StockId)
                .ToDictionary(
                    stockGroup => stockGroup.Key,
                    stockGroup => stockGroup
                        .GroupBy(stockGroup => stockGroup.ProviderName)
                        .ToDictionary(
                            providerGroup => providerGroup.Key,
                            providerGroup => providerGroup
                                .OrderByDescending(x => x.RatingDate)
                                .First()
                                .RatingDate));
        }

    }
}
