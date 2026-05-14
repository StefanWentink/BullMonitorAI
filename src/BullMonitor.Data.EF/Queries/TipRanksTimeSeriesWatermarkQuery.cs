using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace BullMonitor.Data.EF.Queries;

/// <summary>
/// Fetches the maximum stored date per TipRanks time-series table for a given stock
/// in a single database round-trip using type-safe LINQ. EF translates the correlated
/// Max() subqueries into a single SQL plan with 13 stream aggregates.
/// </summary>
internal sealed class TipRanksTimeSeriesWatermarkQuery(
    IFactory<BullMonitorDbContext> DbContextFactory)
    : ITipRanksTimeSeriesWatermarkQuery
{
    public async Task<TipRanksTimeSeriesWatermarks> GetWatermarks(
        int stockId,
        CancellationToken cancellationToken)
    {
        await using var db = await DbContextFactory.Create(cancellationToken);

        var result = await db.Stocks
            .Where(s => s.Id == stockId)
            .Select(s => new TipRanksTimeSeriesWatermarks
            {
                ConsensusMaxDate = s.ConsensusSnapshots.Max(x => (DateOnly?)x.Date),
                InsiderMonthlyMaxDate = s.InsiderMonthlySummaries.Max(x => (DateOnly?)x.Date),
                HedgeFundMaxDate = s.HedgeFundActivities.Max(x => (DateOnly?)x.Date),
                DividendMaxDate = s.Dividends.Max(x => (DateOnly?)x.Date),
                OptionsMaxDate = s.OptionsActivities.Max(x => (DateOnly?)x.Date),
                BuybackMaxDate = s.Buybacks.Max(x => (DateOnly?)x.Date),
                MediaCoverageMaxDate = s.MediaCoverages.Max(x => (DateOnly?)x.Date),
                KpiMaxDate = s.Kpis.Max(x => (DateOnly?)x.Date),
                EarningsMaxDate = s.EarningsRecords.Max(x => x.Date),
                QuarterlyRatioMaxDate = s.QuarterlyRatios.Max(x => (DateOnly?)x.Date),
                AnalystRatingMaxDate = s.AnalystRatings.Max(x => (DateOnly?)x.Date),
                InsiderTransactionMaxDate = s.InsiderTransactions.Max(x => (DateOnly?)x.Date),
                BloggerPostMaxDate = s.BloggerPosts.Max(x => (DateOnly?)x.Date),
            })
            .FirstOrDefaultAsync(cancellationToken);

        return result ?? new TipRanksTimeSeriesWatermarks();
    }
}
