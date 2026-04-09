using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.TipRanks;

namespace BullMonitor.Services.Stock.Extensions;

internal static class TipRanksRatingDataExtensions
{
    internal static TipRanksRating ToRatingEntity(this TipRanksData data, int stockId, DateTime date) =>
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

            ShortInterestPercent = data.ShortInterest?.ShortInterestPercent,
            ShortRatioDays       = data.ShortInterest?.ShortRatioDays,
        };

    internal static StockPrice ToStockPriceEntity(this StockPriceData price, int stockId) =>
        new()
        {
            StockId = stockId,
            Date = price.Date,
            Open = price.Open,
            High = price.High,
            Low = price.Low,
            Close = price.Close,
            AdjustedClose = price.AdjustedClose,
            Volume = price.Volume,
        };
}
