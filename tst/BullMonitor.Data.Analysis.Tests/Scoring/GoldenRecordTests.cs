using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Configuration;
using BullMonitor.Data.Analysis.Services;
using FluentAssertions;
using Xunit;

namespace BullMonitor.Data.Analysis.Tests.Scoring;

/// <summary>
/// Golden-record regression tests for <see cref="StockScoringEngine.Compute"/>.
///
/// These tests pin the full scoring output for two fixed, fully-specified stock profiles
/// to detect any unintended changes to dimension formulas, scoring curves, or weight constants.
///
/// Expected scores for the BULLISH profile (hand-computed from engine formulas):
///   AnalystConviction   ≈  82.5    (14/2/1 "Strong Buy", no FMP/Yahoo, SI=5%)
///   Momentum            ≈  79.7    (RS=85, golden cross 5/5, Technical=75, 52W=57.1%)
///   Fundamental         ≈  87.0    (PE=18, PEG=0.9, PB=2.0, PS=1.8, ROE=24, Fund=78)
///   Growth              ≈  97.0    (ZacksRank=1, EpsGrowth=40%, RevGrowth=18%, Upside=25%, Surprise=0.5)
///   Sentiment           ≈  80.2    (SmartScore=9, News=0.75 buzzed, Bloggers=14, Investor=0.75)
///   AiInsight           ≈  74.4    (AI=80/75/70/72/68)
///   InsiderActivity     ≈  81.7    (3 buyers, 1 seller, 5 buys, 1 sell)
///   Overall             ≈  84.9    (weighted composite, no earnings penalty)
///   Income              present    (DividendYield=2.5%, stable Zacks rank)
/// </summary>
public sealed class GoldenRecordTests
{
    private static readonly StockAnalysisOptions DefaultOptions = new();

    private static Stock SomeStock() => new() { Symbol = "GOLD", Name = "Golden Corp" };

    // ── Bullish profile: all providers, strong signals everywhere ─────────────────

    [Fact]
    public void BullishProfile_AllDimensionsPresent()
    {
        var result = StockScoringEngine.Compute(BullishProfile(), DefaultOptions);

        var names = result.Dimensions.Select(d => d.Name).ToHashSet();
        names.Should().Contain("Overall");
        names.Should().Contain("AnalystConviction");
        names.Should().Contain("Momentum");
        names.Should().Contain("Fundamental");
        names.Should().Contain("Growth");
        names.Should().Contain("Sentiment");
        names.Should().Contain("AiInsight");
        names.Should().Contain("InsiderActivity");
        names.Should().Contain("Income");
    }

    [Fact]
    public void BullishProfile_AnalystConviction_PinnedScore()
    {
        Dimension("AnalystConviction").Should().BeApproximately(82.5, precision: 0.3);
    }

    [Fact]
    public void BullishProfile_Momentum_PinnedScore()
    {
        Dimension("Momentum").Should().BeApproximately(79.7, precision: 0.3);
    }

    [Fact]
    public void BullishProfile_Fundamental_PinnedScore()
    {
        Dimension("Fundamental").Should().BeApproximately(87.0, precision: 0.3);
    }

    [Fact]
    public void BullishProfile_Growth_PinnedScore()
    {
        Dimension("Growth").Should().BeApproximately(97.0, precision: 0.3);
    }

    [Fact]
    public void BullishProfile_Sentiment_PinnedScore()
    {
        Dimension("Sentiment").Should().BeApproximately(80.2, precision: 0.4);
    }

    [Fact]
    public void BullishProfile_AiInsight_PinnedScore()
    {
        Dimension("AiInsight").Should().BeApproximately(74.4, precision: 0.3);
    }

    [Fact]
    public void BullishProfile_InsiderActivity_PinnedScore()
    {
        Dimension("InsiderActivity").Should().BeApproximately(81.7, precision: 0.3);
    }

    [Fact]
    public void BullishProfile_Overall_PinnedScore()
    {
        Dimension("Overall").Should().BeApproximately(84.9, precision: 0.4);
    }

    // ── Income excluded from Overall ──────────────────────────────────────────────

    [Fact]
    public void BullishProfile_Income_PresentButExcludedFromOverallContributors()
    {
        var result = StockScoringEngine.Compute(BullishProfile(), DefaultOptions);

        var income = result.Dimensions.FirstOrDefault(d => d.Name == "Income");
        var overall = result.Dimensions.FirstOrDefault(d => d.Name == "Overall");

        income.Should().NotBeNull();
        income!.Weight.Should().Be(0.0);   // Income has weight=0 (excluded from Overall)
        overall.Should().NotBeNull();
    }

    // ── Bearish profile: weak signals, high short interest ────────────────────────

    [Fact]
    public void BearishProfile_Overall_ScoresLowerThanBullish()
    {
        var bullish = Dimension("Overall", BullishProfile())!.Value;
        var bearish = Dimension("Overall", BearishProfile())!.Value;

        bearish.Should().BeLessThan(bullish);
    }

    [Fact]
    public void BearishProfile_AnalystConviction_CappedByVeryHighShortInterest()
    {
        // Very high short interest (35%) caps conviction at 40
        var conviction = Dimension("AnalystConviction", BearishProfile())!.Value;

        conviction.Should().BeLessThanOrEqualTo(40.0);
    }

    // ── DaysUntilEarnings passthrough ─────────────────────────────────────────────

    [Fact]
    public void BullishProfile_NoEarnings_DaysUntilEarningsNull()
    {
        var result = StockScoringEngine.Compute(BullishProfile(), DefaultOptions);

        result.DaysUntilEarnings.Should().BeNull();
    }

    // ── Helpers ───────────────────────────────────────────────────────────────────

    private static double? Dimension(string name, StockAnalysisData? data = null) =>
        StockScoringEngine.Compute(data ?? BullishProfile(), DefaultOptions)
            .Dimensions.FirstOrDefault(d => d.Name == name)?.Score;

    private static StockAnalysisData BullishProfile() =>
        new()
        {
            Stock = SomeStock(),
            RsRating = 85.0,
            LatestPrice = new StockPrice { Close = 130m },
            LatestTipRanks = new TipRanksRating
            {
                // Analyst conviction
                AnalystBuyCount = 14, AnalystHoldCount = 2, AnalystSellCount = 1,
                AnalystConsensusLabel = "Strong Buy",
                AnalystPriceTarget = 160m, AnalystUpsidePercent = 0.25,
                ShortInterestPercent = 0.05m,

                // AI
                AiScore = 80, AiFinancialScore = 75, AiTechnicalScore = 70,
                AiValuationScore = 72, AiEarningsCallScore = 68,

                // Technicals (golden cross: price 130 > SMA21 120 > SMA50 110 > SMA200 95)
                TechnicalScore = 75,
                TechnicalSma21 = 120.0, TechnicalSma50 = 110.0, TechnicalSma200 = 95.0,

                // Fundamentals
                Pe = 18.0, PegRatio = 0.9, PriceToBook = 2.0, PriceToSales = 1.8,
                ReturnOnEquity = 24.0, FundamentalScore = 78.0, RevenueGrowth = 0.18,

                // Sentiment
                SmartScore = 9,
                NewsSentimentScore = 0.75, NewsBuzzRatio = 1.5,
                BloggerRatioPositive = 0.70, BloggerPositiveCount = 10, BloggerNegativeCount = 4,
                InvestorScore = 0.75, InvestorChange7Days = 0.02, InvestorChange30Days = 0.01,

                // Insider (3 buyers, 1 seller)
                InsiderBuyCount3M = 5, InsiderSellCount3M = 1,
                InsiderBuyersCount3M = 3, InsiderSellersCount3M = 1,
            },
            LatestZacks = new ZacksRating
            {
                ZacksRank = 1,
                Last = 130m,
                EpsCurrentYearEstimate = 5.0m,
                EpsNextYearEstimate = 7.0m,     // 40% EPS growth
                EpsLatestSurprise = 0.5m,
                FiftyTwoWeekHigh = 160m, FiftyTwoWeekLow = 90m,
                DividendYield = 0.025m, TrailingEps = 4.8m, Volatility = 20m,
            },
        };

    private static StockAnalysisData BearishProfile() =>
        new()
        {
            Stock = new Stock { Symbol = "BEAR", Name = "Bear Corp" },
            RsRating = 5.0,   // bottom 5th percentile
            LatestPrice = new StockPrice { Close = 50m },
            LatestTipRanks = new TipRanksRating
            {
                AnalystBuyCount = 1, AnalystHoldCount = 2, AnalystSellCount = 8,
                AnalystConsensusLabel = "Strong Sell",
                ShortInterestPercent = 0.35m,  // very high — caps conviction at 40

                AiScore = 20, AiFinancialScore = 15, AiTechnicalScore = 10,
                AiValuationScore = 18, AiEarningsCallScore = 12,

                TechnicalScore = 15,
                TechnicalSma21 = 80.0, TechnicalSma50 = 90.0, TechnicalSma200 = 110.0,

                Pe = 80.0, PegRatio = 4.0, PriceToBook = 6.0, PriceToSales = 12.0,
                ReturnOnEquity = -5.0, FundamentalScore = 15.0, RevenueGrowth = -0.08,

                SmartScore = 2,
                NewsSentimentScore = 0.2,
                BloggerRatioPositive = 0.2, BloggerPositiveCount = 1, BloggerNegativeCount = 5,
                InvestorScore = 0.15, InvestorChange7Days = -0.04, InvestorChange30Days = -0.02,

                InsiderBuyCount3M = 0, InsiderSellCount3M = 8,
                InsiderBuyersCount3M = 0, InsiderSellersCount3M = 4,
            },
            LatestZacks = new ZacksRating
            {
                ZacksRank = 5,
                Last = 50m,
                EpsCurrentYearEstimate = 2.0m,
                EpsNextYearEstimate = 1.5m,   // shrinking EPS
                EpsLatestSurprise = -0.5m,
                FiftyTwoWeekHigh = 100m, FiftyTwoWeekLow = 45m,
            },
        };
}
