using BullMonitor.Data.Abstractions.Models;

using stockEntity = BullMonitor.Data.Abstractions.Entities.Stock;

namespace BullMonitor.Data.Abstractions.Extensions;

public static class StockEntityExtensions
{
    public static StockAnalysisData ToStockAnalysisData(this stockEntity stock)
        => new()
        {
            Stock = stock,
            LatestZacks = stock.ZacksRatings.FirstOrDefault(),
            LatestTipRanks = stock.TipRanksRatings.FirstOrDefault(),
            PreviousTipRanks = stock.TipRanksRatings.Skip(1).FirstOrDefault(),
            LatestPrice = stock.Prices.FirstOrDefault(),
            LatestFmp = stock.FmpRatings.FirstOrDefault(),
            LatestYahoo = stock.YahooRatings.FirstOrDefault(),
            EarningsHistory = stock.EarningsRecords.ToList(),
            HedgeFundTrend = stock.HedgeFundActivities.ToList(),
            OptionsFlow = stock.OptionsActivities.ToList(),
            RecentAnalystRatings = stock.AnalystRatings.ToList(),
            LatestFinraShortInterest = stock.ShortInterests.FirstOrDefault(),
            PreviousFinraShortInterest = stock.ShortInterests.Skip(1).FirstOrDefault(),
            InsiderTransactions = stock.InsiderTransactions.ToList(),
            ShortVolumeDaily = stock.ShortVolumeDaily.ToList(),
            ConsensusHistory = stock.ConsensusSnapshots
                .Where(s => !s.IsTopAnalysts)
                .OrderBy(s => s.Date)
                .ToList(),
        };
}
