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
///   Fundamental         ≈  87.3    (PE=18→0.925, PEG=0.9→0.98, PB=2.0→0.80, PS=1.8→0.98, ROE=24→0.73, Fund=78→0.78; smooth curves)
///   Growth              ≈  86.5    (ZacksRank=1, EpsGrowth=40%→0.86, RevGrowth=18%→0.71, LiveUpside=23.08%→0.792, Surprise=0.5→1.0; smooth curves)
///   Sentiment           ≈  80.2    (SmartScore=9, News=0.75 buzzed, Bloggers=14, Investor=0.75)
///   AiInsight           ≈  74.4    (AI=80/75/70/72/68)
///   InsiderActivity     ≈  82.0    (3 buyers, 1 seller, 5 buys, 1 sell — log-ratio formula; coverage=1.0, logRatio=ln(2)≈0.693)
///   Overall             ≈  84.1    (weighted geometric mean, no earnings penalty)
///   Income              present    (DividendYield=2.5%, stable Zacks rank)
///   Execution           ≈  91.5    (EPS streak=4, Rev streak=4, all raises, HF accumulating 5%, PCR=0.70; weights 35/15/25/15/10)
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
        names.Should().Contain("Execution");
    }

    [Fact]
    public void BullishProfile_AnalystConviction_PinnedScore()
    {
        Dimension("AnalystConviction").Should().BeApproximately(82.5, precision: 0.3);
    }

    [Fact]
    public void BullishProfile_Momentum_PinnedScore()
    {
        // Momentum12M=0.30 → PiecewiseLinear between (0.25,0.78) and (0.40,0.90) → 0.82 → leaf=82 (was 78 under switch).
        Dimension("Momentum").Should().BeApproximately(77.4, precision: 0.3);
    }

    [Fact]
    public void BullishProfile_Fundamental_PinnedScore()
    {
        // Piecewise-linear curves: PE=18→0.925 (was 0.75), PEG=0.9→0.98 (was 1.0), PB=2.0→0.80 (was 0.70),
        // PS=1.8→0.98 (was 1.0), ROE=24→0.73 (was 0.85) — smooth interpolation raises mid-band accuracy.
        Dimension("Fundamental").Should().BeApproximately(87.3, precision: 0.3);
    }

    [Fact]
    public void BullishProfile_Growth_PinnedScore()
    {
        // Piecewise-linear curves: EpsGrowth(40%)→0.86, RevGrowth(18%)→0.71, EpsSurprise(0.5)→1.0.
        // Live analyst upside: AnalystPriceTarget=160, Close=130 → (160-130)/130 = 23.08 %
        // AnalystUpside(0.2308): PL between (0.20,0.70)-(0.30,1.00): t=0.308 → 0.792 → leaf=79.2
        // (stored AnalystUpsidePercent=0.25 → leaf=85 would have given 87.7; live price moves the score daily)
        Dimension("Growth").Should().BeApproximately(86.5, precision: 0.3);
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
        // netScore = 0.5 + (ln(4/2)/4.0)*1.0 = 0.6733 → leaf=67.3; cluster=3→1.0 → leaf=100
        // WeightedScore = 67.3×0.55 + 100×0.45 = 82.0
        Dimension("InsiderActivity").Should().BeApproximately(82.0, precision: 0.5);
    }

    [Fact]
    public void BullishProfile_Overall_PinnedScore()
    {
        Dimension("Overall").Should().BeApproximately(82.6, precision: 0.3);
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

    // ── Execution dimension (weight=0, excluded from Overall) ────────────────────

    [Fact]
    public void BullishProfile_Execution_PinnedScore()
    {
        // EpsBeatStreak=4 → 0.95 → leaf=95 (weight 0.35)
        // RevenueBeatStreak=4 → 0.95 → leaf=95 (weight 0.15)
        // PtRevision: composite≈0.623 → PiecewiseLinear between (0.55,0.70)-(0.65,0.85) → 0.809 → leaf=80.9 (weight 0.25)
        // HedgeFund: Q4=+5%→1.00 (w=1.0), Q3=+3.2%→PL between (0.02,0.85)-(0.05,1.00)→0.908 (w=0.5) → 0.969 → leaf=96.9 (weight 0.15)
        // Options: PCR avg=0.70 → PiecewiseLinear between (0.60,1.00)-(0.80,0.85) → 0.925 → leaf=92.5 (weight 0.10)
        // WeightedScore = (95×0.35 + 95×0.15 + 80.9×0.25 + 96.9×0.15 + 92.5×0.10)
        //              = 33.25+14.25+20.23+14.54+9.25 = 91.5
        Dimension("Execution").Should().BeApproximately(91.5, precision: 0.5);
    }

    [Fact]
    public void BearishProfile_Execution_PinnedScore()
    {
        // EpsBeatStreak=0 → leaf=0 (weight 0.35); RevenueBeat=null (weight 0.15, missing).
        // PtRevision: composite≈0.182 → PiecewiseLinear between (0.00,0.02)-(0.25,0.20) → 0.151 → leaf=15.1 (weight 0.25)
        // HedgeFund: Q4=−12%→0.02 (floor, w=1.0), Q3=−7.1%→PL→0.084 (w=0.5) → 0.041 → leaf=4.1 (weight 0.15)
        // Options: PCR avg=1.70 → PiecewiseLinear between (1.50,0.25)-(2.50,0.05) → 0.21 → leaf=21 (weight 0.10)
        // coveredWeight=0.85; sum=0+3.775+0.615+2.10=6.49; norm=7.64; mult≈0.942 → ≈7.2
        Dimension("Execution", BearishProfile()).Should().BeApproximately(7.2, precision: 0.5);
    }

    [Fact]
    public void BullishProfile_Execution_ExcludedFromOverallContributors()
    {
        var result = StockScoringEngine.Compute(BullishProfile(), DefaultOptions);

        var execution = result.Dimensions.FirstOrDefault(d => d.Name == "Execution");
        execution.Should().NotBeNull();
        execution!.Weight.Should().Be(0.0);
    }

    // ── Investment profile classification ─────────────────────────────────────────

    [Fact]
    public void BullishProfile_AllThreeHorizons_AndIsDiamond()
    {
        var result = StockScoringEngine.Compute(BullishProfile(), DefaultOptions);

        result.InvestmentProfile.IsLongTermBuy.Should().BeTrue("fundamental≥70, growth≥62, conviction≥60, SI<15%, SmartScore=9≥7, streak=4≥3");
        result.InvestmentProfile.IsMediumTermBuy.Should().BeTrue("overall≥65, conviction≥62, growth≥58, upside=25%≥12%, insiderActivity≥48");
        result.InvestmentProfile.IsQuickWin.Should().BeTrue("momentum≥72, RS=85≥75, conviction≥65, sentiment≥60, SI<20%, no earnings risk");
        result.InvestmentProfile.IsDiamond.Should().BeTrue("QuickWin && (LongTerm || MediumTerm)");
    }

    [Fact]
    public void BearishProfile_NoHorizons_NotDiamond()
    {
        var result = StockScoringEngine.Compute(BearishProfile(), DefaultOptions);

        result.InvestmentProfile.IsLongTermBuy.Should().BeFalse();
        result.InvestmentProfile.IsMediumTermBuy.Should().BeFalse();
        result.InvestmentProfile.IsQuickWin.Should().BeFalse();
        result.InvestmentProfile.IsDiamond.Should().BeFalse();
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
                AnalystBuyCount = 14,
                AnalystHoldCount = 2,
                AnalystSellCount = 1,
                AnalystConsensusLabel = "Strong Buy",
                AnalystPriceTarget = 160m,
                AnalystUpsidePercent = 0.25,
                ShortInterestPercent = 0.05m,

                // AI
                AiScore = 80,
                AiFinancialScore = 75,
                AiTechnicalScore = 70,
                AiValuationScore = 72,
                AiEarningsCallScore = 68,

                // Technicals (golden cross: price 130 > SMA21 120 > SMA50 110 > SMA200 95)
                TechnicalScore = 75,
                TechnicalMomentum12M = 0.30,
                TechnicalSma21 = 120.0,
                TechnicalSma50 = 110.0,
                TechnicalSma200 = 95.0,

                // Fundamentals
                Pe = 18.0,
                PegRatio = 0.9,
                PriceToBook = 2.0,
                PriceToSales = 1.8,
                ReturnOnEquity = 24.0,
                FundamentalScore = 78.0,
                RevenueGrowth = 0.18,

                // Sentiment
                SmartScore = 9,
                NewsSentimentScore = 0.75,
                NewsBuzzRatio = 1.5,
                BloggerRatioPositive = 0.70,
                BloggerPositiveCount = 10,
                BloggerNegativeCount = 4,
                InvestorScore = 0.75,
                InvestorChange7Days = 0.02,
                InvestorChange30Days = 0.01,

                // Insider (3 buyers, 1 seller)
                InsiderBuyCount3M = 5,
                InsiderSellCount3M = 1,
                InsiderBuyersCount3M = 3,
                InsiderSellersCount3M = 1,
            },
            LatestZacks = new ZacksRating
            {
                ZacksRank = 1,
                Last = 130m,
                EpsCurrentYearEstimate = 5.0m,
                EpsNextYearEstimate = 7.0m,     // 40% EPS growth
                EpsLatestSurprise = 0.5m,
                FiftyTwoWeekHigh = 160m,
                FiftyTwoWeekLow = 90m,
                DividendYield = 0.025m,
                TrailingEps = 4.8m,
                Volatility = 20m,
            },
            // Execution signals — streak=4 EPS + streak=4 revenue, all analysts raised PT, HF accumulating, bullish options
            EarningsHistory =
            [
                new TipRanksEarningsRecord { FiscalYear = 2024, FiscalQuarter = 4, EpsSurprisePercent = 0.08, RevenueSurprisePercent = 0.05 },
                new TipRanksEarningsRecord { FiscalYear = 2024, FiscalQuarter = 3, EpsSurprisePercent = 0.05, RevenueSurprisePercent = 0.03 },
                new TipRanksEarningsRecord { FiscalYear = 2024, FiscalQuarter = 2, EpsSurprisePercent = 0.04, RevenueSurprisePercent = 0.04 },
                new TipRanksEarningsRecord { FiscalYear = 2024, FiscalQuarter = 1, EpsSurprisePercent = 0.03, RevenueSurprisePercent = 0.02 },
            ],
            HedgeFundTrend =
            [
                new TipRanksHedgeFundActivity { Date = new DateOnly(2024, 12, 31), TotalShares = 1_000_000, SharesChange = 50_000 },
                new TipRanksHedgeFundActivity { Date = new DateOnly(2024, 9, 30),  TotalShares = 950_000,   SharesChange = 30_000 },
            ],
            OptionsFlow =
            [
                new TipRanksOptionsActivity { Date = new DateOnly(2025, 4, 7), PutCallRatio = 0.70 },
                new TipRanksOptionsActivity { Date = new DateOnly(2025, 4, 4), PutCallRatio = 0.72 },
                new TipRanksOptionsActivity { Date = new DateOnly(2025, 4, 3), PutCallRatio = 0.68 },
            ],
            RecentAnalystRatings =
            [
                new TipRanksAnalystRating { NewRating = "buy", RatingDate = DateOnly.FromDateTime(DateTime.Today).AddDays(-10), PriceTarget = 165m, PreviousPriceTarget = 155m },
                new TipRanksAnalystRating { NewRating = "buy", RatingDate = DateOnly.FromDateTime(DateTime.Today).AddDays(-15), PriceTarget = 160m, PreviousPriceTarget = 150m },
                new TipRanksAnalystRating { NewRating = "buy", RatingDate = DateOnly.FromDateTime(DateTime.Today).AddDays(-30), PriceTarget = 158m, PreviousPriceTarget = 145m },
            ],
        };

    private static StockAnalysisData BearishProfile() =>
        new()
        {
            Stock = new Stock { Symbol = "BEAR", Name = "Bear Corp" },
            RsRating = 5.0,   // bottom 5th percentile
            LatestPrice = new StockPrice { Close = 50m },
            LatestTipRanks = new TipRanksRating
            {
                AnalystBuyCount = 1,
                AnalystHoldCount = 2,
                AnalystSellCount = 8,
                AnalystConsensusLabel = "Strong Sell",
                ShortInterestPercent = 0.35m,  // very high — caps conviction at 40

                AiScore = 20,
                AiFinancialScore = 15,
                AiTechnicalScore = 10,
                AiValuationScore = 18,
                AiEarningsCallScore = 12,

                TechnicalScore = 15,
                TechnicalSma21 = 80.0,
                TechnicalSma50 = 90.0,
                TechnicalSma200 = 110.0,

                Pe = 80.0,
                PegRatio = 4.0,
                PriceToBook = 6.0,
                PriceToSales = 12.0,
                ReturnOnEquity = -5.0,
                FundamentalScore = 15.0,
                RevenueGrowth = -0.08,

                SmartScore = 2,
                NewsSentimentScore = 0.2,
                BloggerRatioPositive = 0.2,
                BloggerPositiveCount = 1,
                BloggerNegativeCount = 5,
                InvestorScore = 0.15,
                InvestorChange7Days = -0.04,
                InvestorChange30Days = -0.02,

                InsiderBuyCount3M = 0,
                InsiderSellCount3M = 8,
                InsiderBuyersCount3M = 0,
                InsiderSellersCount3M = 4,
            },
            LatestZacks = new ZacksRating
            {
                ZacksRank = 5,
                Last = 50m,
                EpsCurrentYearEstimate = 2.0m,
                EpsNextYearEstimate = 1.5m,   // shrinking EPS
                EpsLatestSurprise = -0.5m,
                FiftyTwoWeekHigh = 100m,
                FiftyTwoWeekLow = 45m,
            },
            // Execution signals — streak=0 (last quarter missed), analysts cut targets, HF exiting, bearish options
            EarningsHistory =
            [
                new TipRanksEarningsRecord { FiscalYear = 2024, FiscalQuarter = 4, EpsSurprisePercent = -0.10 },
                new TipRanksEarningsRecord { FiscalYear = 2024, FiscalQuarter = 3, EpsSurprisePercent =  0.01 },
            ],
            HedgeFundTrend =
            [
                new TipRanksHedgeFundActivity { Date = new DateOnly(2024, 12, 31), TotalShares = 500_000, SharesChange = -60_000 },
                new TipRanksHedgeFundActivity { Date = new DateOnly(2024, 9, 30),  TotalShares = 560_000, SharesChange = -40_000 },
            ],
            OptionsFlow =
            [
                new TipRanksOptionsActivity { Date = new DateOnly(2025, 4, 7), PutCallRatio = 1.70 },
                new TipRanksOptionsActivity { Date = new DateOnly(2025, 4, 4), PutCallRatio = 1.80 },
                new TipRanksOptionsActivity { Date = new DateOnly(2025, 4, 3), PutCallRatio = 1.60 },
            ],
            RecentAnalystRatings =
            [
                new TipRanksAnalystRating { NewRating = "sell", RatingDate = DateOnly.FromDateTime(DateTime.Today).AddDays(-5),  PriceTarget = 45m, PreviousPriceTarget = 55m },
                new TipRanksAnalystRating { NewRating = "sell", RatingDate = DateOnly.FromDateTime(DateTime.Today).AddDays(-20), PriceTarget = 48m, PreviousPriceTarget = 60m },
            ],
        };
}
