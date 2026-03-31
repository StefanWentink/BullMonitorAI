using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Mine.Abstractions;

namespace BullMonitor.Services.Stock.Extensions;

internal static class TipRanksSnapshotDataExtensions
{
    internal static TipRanksSnapshot ToEntity(this TipRanksSnapshotData snapshot, int stockId, DateTime syncDate) =>
        new()
        {
            StockId  = stockId,
            SyncDate = syncDate,

            AllBuyCount        = snapshot.AllBuyCount,
            AllHoldCount       = snapshot.AllHoldCount,
            AllSellCount       = snapshot.AllSellCount,
            AllConsensus       = snapshot.AllConsensus,
            AllPriceTarget     = snapshot.AllPriceTarget,
            AllHighPriceTarget = snapshot.AllHighPriceTarget,
            AllLowPriceTarget  = snapshot.AllLowPriceTarget,
            // Source fraction (0.063) → stored as percentage (6.3)
            AllUpsidePercent   = (decimal?)(snapshot.AllUpsidePercent * 100),

            BestBuyCount        = snapshot.BestBuyCount,
            BestHoldCount       = snapshot.BestHoldCount,
            BestSellCount       = snapshot.BestSellCount,
            BestConsensus       = snapshot.BestConsensus,
            BestPriceTarget     = snapshot.BestPriceTarget,
            BestHighPriceTarget = snapshot.BestHighPriceTarget,
            BestLowPriceTarget  = snapshot.BestLowPriceTarget,
            BestUpsidePercent   = (decimal?)(snapshot.BestUpsidePercent * 100),

            LastRatingDate = snapshot.LastRatingDate,

            AiScore             = (byte?)snapshot.AiScore,
            AiRating            = snapshot.AiRating,
            AiFinancialScore    = (byte?)snapshot.AiFinancialScore,
            AiTechnicalScore    = (byte?)snapshot.AiTechnicalScore,
            AiValuationScore    = (byte?)snapshot.AiValuationScore,
            AiEarningsCallScore = (byte?)snapshot.AiEarningsCallScore,

            SentimentScore         = (decimal?)snapshot.SentimentScore,
            SentimentPositiveRatio = (decimal?)snapshot.SentimentPositiveRatio,
            SentimentNegativeRatio = (decimal?)snapshot.SentimentNegativeRatio,
            SentimentLabel         = snapshot.SentimentLabel,
            BuzzRatio              = (decimal?)snapshot.BuzzRatio,
            BuzzArticlesLastWeek   = snapshot.BuzzArticlesLastWeek,
            BuzzWeeklyAvg          = snapshot.BuzzWeeklyAvg,

            EpsReported    = (decimal?)snapshot.EpsReported,
            EpsEstimate    = (decimal?)snapshot.EpsEstimate,
            EpsForecast    = (decimal?)snapshot.EpsForecast,
            ForwardPeRatio = (decimal?)snapshot.ForwardPeRatio,
            ForwardPsRatio = (decimal?)snapshot.ForwardPsRatio,
        };

    internal static StockPrice ToStockPriceEntity(this TipRanksSnapshotData snapshot, int stockId, DateTime date) =>
        new()
        {
            StockId       = stockId,
            Date          = date,
            Open          = snapshot.CurrentPrice!.Value,
            High          = snapshot.CurrentPrice.Value,
            Low           = snapshot.CurrentPrice.Value,
            Close         = snapshot.CurrentPrice.Value,
            AdjustedClose = snapshot.CurrentPrice.Value,
            Volume        = snapshot.CurrentVolume ?? 0L,
        };
}
