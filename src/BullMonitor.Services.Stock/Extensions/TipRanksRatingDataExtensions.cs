using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Mine.Abstractions.TipRanks;

namespace BullMonitor.Services.Stock.Extensions;

internal static class TipRanksRatingDataExtensions
{
    internal static TipRanksRating ToRatingEntity(this TipRanksData data, int stockId, DateOnly date) =>
        new()
        {
            StockId = stockId,
            RatingDate = date,

            SmartScore = data.SmartScore?.Value,

            AnalystBuyCount = data.RatingConsensus?.BuyCount,
            AnalystHoldCount = data.RatingConsensus?.HoldCount,
            AnalystSellCount = data.RatingConsensus?.SellCount,
            AnalystConsensusLabel = data.RatingConsensus?.ConsensusRating,
            AnalystPriceTarget = data.RatingConsensus?.AveragePriceTarget,
            AnalystUpsidePercent = data.RatingConsensus?.UpsidePercent,
            AnalystHighPriceTarget = data.RatingConsensus?.HighPriceTarget,
            AnalystLowPriceTarget = data.RatingConsensus?.LowPriceTarget,

            BestAnalystBuyCount = data.RatingConsensus?.BestBuyCount,
            BestAnalystHoldCount = data.RatingConsensus?.BestHoldCount,
            BestAnalystSellCount = data.RatingConsensus?.BestSellCount,
            BestAnalystConsensusLabel = data.RatingConsensus?.BestConsensusRating,
            BestAnalystPriceTarget = data.RatingConsensus?.BestAveragePriceTarget,
            BestAnalystUpsidePercent = data.RatingConsensus?.BestUpsidePercent,
            BestAnalystHighPriceTarget = data.RatingConsensus?.BestHighPriceTarget,
            BestAnalystLowPriceTarget = data.RatingConsensus?.BestLowPriceTarget,

            AiScore = data.Snapshot?.AiScore,
            AiRating = data.Snapshot?.AiRating,
            AiFinancialScore = data.Snapshot?.AiFinancialScore,
            AiTechnicalScore = data.Snapshot?.AiTechnicalScore,
            AiValuationScore = data.Snapshot?.AiValuationScore,
            AiEarningsCallScore = data.Snapshot?.AiEarningsCallScore,

            TechnicalScore = data.Technical?.Score,
            TechnicalRating = data.Technical?.RatingId,
            TechnicalMomentum12M = data.Technical?.MomentumTwelveMonths,
            TechnicalSma21 = data.Technical?.Sma21,
            TechnicalSma50 = data.Technical?.Sma50,
            TechnicalSma200 = data.Technical?.Sma200,

            FundamentalScore = data.Fundamentals?.Score,
            Pe = data.Fundamentals?.Pe,
            PegRatio = data.Fundamentals?.PegRatio,
            PriceToBook = data.Fundamentals?.PriceToBook,
            PriceToSales = data.Fundamentals?.PriceToSales,
            Yield = data.Fundamentals?.Yield,
            MarketCap = data.Fundamentals?.MarketCap,
            ReturnOnEquity = data.Fundamentals?.ReturnOnEquity,
            RevenueGrowth = data.Fundamentals?.RevenueGrowth,

            NewsSentimentScore = data.Sentiment?.Score,
            NewsSentimentLabel = data.Sentiment?.SentimentLabel,
            NewsBuzzRatio = data.Sentiment?.Buzz?.BuzzRatio,

            BloggerSignal = data.BloggerSentiment?.Signal,
            BloggerPositiveCount = data.BloggerSentiment?.PositiveCount,
            BloggerNegativeCount = data.BloggerSentiment?.NegativeCount,
            BloggerRatioPositive = data.BloggerSentiment?.RatioPositive,

            InvestorScore = data.InvestorActivity?.Score,
            InvestorSentiment = data.InvestorActivity?.Sentiment,
            InvestorHolding = data.InvestorActivity?.Holding,
            InvestorChange7Days = data.InvestorActivity?.Change7Days,
            InvestorChange30Days = data.InvestorActivity?.Change30Days,

            InsiderBuyCount3M     = data.InsiderActivity?.BuyCount,
            InsiderSellCount3M    = data.InsiderActivity?.SellCount,
            InsiderBuyersCount3M  = data.InsiderActivity?.BuyersCount,
            InsiderSellersCount3M = data.InsiderActivity?.SellersCount,

            // Extended fundamentals — already in FundamentalsData, now stored in the rating row
            EpsGrowth             = data.Fundamentals?.EpsGrowth,
            EpsTtm                = data.Fundamentals?.EpsTtm,
            YieldForward          = data.Fundamentals?.YieldForward,
            PayoutRatio           = data.Fundamentals?.PayoutRatio,
            EnterpriseValue       = data.Fundamentals?.EnterpriseValue,
            PriceFreeCashFlowRatio = data.Fundamentals?.PriceFreeCashFlowRatio,
            Beta                  = data.Fundamentals?.Beta,

            // Extended technical indicators — from stock-technical-analysis endpoint
            TechnicalRsi14           = data.Technical?.Rsi14,
            TechnicalMacdLine        = data.Technical?.MacdLine,
            TechnicalMacdSignal      = data.Technical?.MacdSignal,
            TechnicalBollingerUpper  = data.Technical?.BollingerUpper,
            TechnicalBollingerLower  = data.Technical?.BollingerLower,
            TechnicalBuyCount        = data.Technical?.TechnicalBuyCount,
            TechnicalNeutralCount    = data.Technical?.TechnicalNeutralCount,
            TechnicalSellCount       = data.Technical?.TechnicalSellCount,

            // Extended statistics — from stock-statistics/financial.ttm.ratios
            StatNetMargin       = data.ShortInterest?.NetMargin,
            StatGrossMargin     = data.ShortInterest?.GrossMargin,
            StatOperatingMargin = data.ShortInterest?.OperatingMargin,
            StatDebtToEquity    = data.ShortInterest?.DebtToEquity,
            StatCurrentRatio    = data.ShortInterest?.CurrentRatio,
            StatReturnOnAssets  = data.ShortInterest?.ReturnOnAssets,
        };
}
