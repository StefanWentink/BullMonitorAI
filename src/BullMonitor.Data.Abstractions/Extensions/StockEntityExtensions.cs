using BullMonitor.Data.Abstractions.Models;

using stockEntity = BullMonitor.Data.Abstractions.Entities.Stock;

namespace BullMonitor.Data.Abstractions.Extensions;

public static class StockEntityExtensions
{
    public static StockAnalysisData ToStockAnalysisData(this stockEntity stock)
        => new()
        {
            Stock = stock,
            ZacksRatingHistory = stock.ZacksRatings
                .OrderByDescending(z => z.Date)
                .ToList(),
            TipRanksRatingHistory = stock.TipRanksRatings
                .OrderByDescending(t => t.Date)
                .ToList(),
            PriceHistory = stock.Prices.ToList(),
            EarningsHistory = stock.EarningsRecords.ToList(),
            HedgeFundTrend = stock.HedgeFundActivities.ToList(),
            OptionsFlow = stock.OptionsActivities.ToList(),
            AnalystRatings = stock.AnalystRatings.ToList(),
            LatestFinraShortInterest = stock.ShortInterests.FirstOrDefault(),
            PreviousFinraShortInterest = stock.ShortInterests.Skip(1).FirstOrDefault(),
            InsiderTransactions = stock.InsiderTransactions.ToList(),
            ShortVolumeDaily = stock.ShortVolumeDaily.ToList(),
            ConsensusHistory = stock.ConsensusSnapshots
                .Where(s => !s.IsTopAnalysts)
                .OrderBy(s => s.Date)
                .ToList(),
            DrugPipeline = stock.DrugPipelineEntries.ToList(),
            EdgarMetrics = EdgarMetricsComputer.Compute(stock.EdgarFundamentals.ToList()),
            FinvizHistory = stock.FinvizSnapshots
                .OrderByDescending(f => f.Date)
                .ToList(),
        };
}
