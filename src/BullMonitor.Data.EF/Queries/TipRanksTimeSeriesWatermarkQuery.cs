using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace BullMonitor.Data.EF.Queries;

/// <summary>
/// Fetches the maximum stored date per TipRanks time-series table for a given stock
/// in a single database round-trip. This replaces 13 individual per-table queries
/// that were previously executed sequentially during each sync.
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

        // Single round-trip: 13 scalar subqueries, each hits the clustered index.
        // SQL Server optimizes these into a single plan with 13 stream aggregates.
        var result = await db.Database.SqlQuery<WatermarkRow>(
            $"""
             SELECT
                 (SELECT MAX(Date) FROM TipRanksConsensusSnapshots WHERE StockId = {stockId}) AS ConsensusMaxDate,
                 (SELECT MAX(Date) FROM TipRanksInsiderMonthlySummaries WHERE StockId = {stockId}) AS InsiderMonthlyMaxDate,
                 (SELECT MAX(Date) FROM TipRanksHedgeFundActivities WHERE StockId = {stockId}) AS HedgeFundMaxDate,
                 (SELECT MAX(Date) FROM TipRanksDividends WHERE StockId = {stockId}) AS DividendMaxDate,
                 (SELECT MAX(Date) FROM TipRanksOptionsActivities WHERE StockId = {stockId}) AS OptionsMaxDate,
                 (SELECT MAX(Date) FROM TipRanksBuybacks WHERE StockId = {stockId}) AS BuybackMaxDate,
                 (SELECT MAX(Date) FROM TipRanksMediaCoverages WHERE StockId = {stockId}) AS MediaCoverageMaxDate,
                 (SELECT MAX(Date) FROM TipRanksKpis WHERE StockId = {stockId}) AS KpiMaxDate,
                 (SELECT MAX(Date) FROM TipRanksEarningsRecords WHERE StockId = {stockId}) AS EarningsMaxDate,
                 (SELECT MAX(Date) FROM TipRanksQuarterlyRatios WHERE StockId = {stockId}) AS QuarterlyRatioMaxDate,
                 (SELECT MAX(TransactionDate) FROM TipRanksInsiderTransactions WHERE StockId = {stockId}) AS InsiderTransactionMaxDate,
                 (SELECT MAX(Date) FROM TipRanksAnalystRatings WHERE StockId = {stockId}) AS AnalystRatingMaxDate,
                 (SELECT MAX(Date) FROM TipRanksBloggerPosts WHERE StockId = {stockId}) AS BloggerPostMaxDate
             """)
            .FirstOrDefaultAsync(cancellationToken);

        if (result is null) return new TipRanksTimeSeriesWatermarks();

        return new TipRanksTimeSeriesWatermarks
        {
            ConsensusMaxDate = result.ConsensusMaxDate,
            InsiderMonthlyMaxDate = result.InsiderMonthlyMaxDate,
            HedgeFundMaxDate = result.HedgeFundMaxDate,
            DividendMaxDate = result.DividendMaxDate,
            OptionsMaxDate = result.OptionsMaxDate,
            BuybackMaxDate = result.BuybackMaxDate,
            MediaCoverageMaxDate = result.MediaCoverageMaxDate,
            KpiMaxDate = result.KpiMaxDate,
            EarningsMaxDate = result.EarningsMaxDate,
            QuarterlyRatioMaxDate = result.QuarterlyRatioMaxDate,
            AnalystRatingMaxDate = result.AnalystRatingMaxDate,
            InsiderTransactionMaxDate = result.InsiderTransactionMaxDate,
            BloggerPostMaxDate = result.BloggerPostMaxDate,
        };
    }

    /// <summary>Row shape returned by the watermark query. EF SqlQuery requires a concrete type.</summary>
    private sealed class WatermarkRow
    {
        public DateOnly? ConsensusMaxDate { get; set; }
        public DateOnly? InsiderMonthlyMaxDate { get; set; }
        public DateOnly? HedgeFundMaxDate { get; set; }
        public DateOnly? DividendMaxDate { get; set; }
        public DateOnly? OptionsMaxDate { get; set; }
        public DateOnly? BuybackMaxDate { get; set; }
        public DateOnly? MediaCoverageMaxDate { get; set; }
        public DateOnly? KpiMaxDate { get; set; }
        public DateOnly? EarningsMaxDate { get; set; }
        public DateOnly? QuarterlyRatioMaxDate { get; set; }
        public DateOnly? AnalystRatingMaxDate { get; set; }
        public DateOnly? InsiderTransactionMaxDate { get; set; }
        public DateOnly? BloggerPostMaxDate { get; set; }
    }
}
