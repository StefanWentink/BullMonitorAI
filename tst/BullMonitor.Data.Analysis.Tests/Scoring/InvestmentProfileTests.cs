using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Configuration;
using BullMonitor.Data.Analysis.Services;
using FluentAssertions;
using Xunit;

namespace BullMonitor.Data.Analysis.Tests.Scoring;

/// <summary>
/// Unit tests for <see cref="InvestmentProfile"/> classification in <see cref="StockScoringEngine"/>.
///
/// Three independent horizons — tested via individual threshold gates.
/// IsDiamond is a derived property (QuickWin &amp;&amp; (LongTerm || MediumTerm)).
///
/// Threshold defaults (from <see cref="StockAnalysisOptions"/>):
///   LongTerm:   Fundamental≥70, Growth≥62, Conviction≥60, SI&lt;15%, SmartScore≥7 OR AiInsight≥60, EpsBeatStreak≥3
///   MediumTerm: Overall≥62, Conviction≥62, Growth≥58, AnalystUpside≥12%, InsiderActivity≥48 OR HFAccumulating
///   QuickWin:   Momentum≥72, RS≥75, Conviction≥65, Sentiment≥60, SI&lt;20%, NOT in earnings-risk window
/// </summary>
public sealed class InvestmentProfileTests
{
    private static readonly StockAnalysisOptions DefaultOptions = new();

    // ── IsDiamond derivation ──────────────────────────────────────────────────────

    [Fact]
    public void IsDiamond_RequiresQuickWin()
    {
        // A stock that is LongTerm + MediumTerm but NOT QuickWin is NOT a diamond
        var profile = new BullMonitor.Data.Analysis.Models.InvestmentProfile
        {
            IsLongTermBuy = true,
            IsMediumTermBuy = true,
            IsQuickWin = false,
        };

        profile.IsDiamond.Should().BeFalse();
    }

    [Fact]
    public void IsDiamond_QuickWinAlone_IsNotDiamond()
    {
        // A pure momentum play with no fundamental backing is not a diamond
        var profile = new BullMonitor.Data.Analysis.Models.InvestmentProfile
        {
            IsLongTermBuy = false,
            IsMediumTermBuy = false,
            IsQuickWin = true,
        };

        profile.IsDiamond.Should().BeFalse();
    }

    [Fact]
    public void IsDiamond_QuickWinAndLongTerm_IsDiamond()
    {
        var profile = new BullMonitor.Data.Analysis.Models.InvestmentProfile
        {
            IsLongTermBuy = true,
            IsMediumTermBuy = false,
            IsQuickWin = true,
        };

        profile.IsDiamond.Should().BeTrue();
    }

    [Fact]
    public void IsDiamond_QuickWinAndMediumTerm_IsDiamond()
    {
        var profile = new BullMonitor.Data.Analysis.Models.InvestmentProfile
        {
            IsLongTermBuy = false,
            IsMediumTermBuy = true,
            IsQuickWin = true,
        };

        profile.IsDiamond.Should().BeTrue();
    }

    [Fact]
    public void IsDiamond_AllThreeHorizons_IsDiamond()
    {
        var profile = new BullMonitor.Data.Analysis.Models.InvestmentProfile
        {
            IsLongTermBuy = true,
            IsMediumTermBuy = true,
            IsQuickWin = true,
        };

        profile.IsDiamond.Should().BeTrue();
    }

    // ── QuickWin: earnings risk window blocks classification ──────────────────────

    [Fact]
    public void QuickWin_BlockedByEarningsRiskWindow()
    {
        // A stock with all QuickWin signals but an earnings date within 14 days is blocked
        var data = StrongMomentumData();
        data.LatestZacks!.NextEarningsDate = DateOnly.FromDateTime(DateTime.Today).AddDays(5);

        var result = StockScoringEngine.Compute(data, DefaultOptions);

        result.InvestmentProfile.IsQuickWin.Should().BeFalse("earnings event is within the risk window");
    }

    [Fact]
    public void QuickWin_EarningsOutsideWindow_NotBlocked()
    {
        // Same stock but earnings are 30 days away — outside the 14-day window
        var data = StrongMomentumData();
        data.LatestZacks!.NextEarningsDate = DateOnly.FromDateTime(DateTime.Today).AddDays(30);

        var result = StockScoringEngine.Compute(data, DefaultOptions);

        result.InvestmentProfile.IsQuickWin.Should().BeTrue("earnings are outside the risk window");
    }

    [Fact]
    public void QuickWin_NoEarningsDate_NotBlocked()
    {
        // No upcoming earnings date known — risk window does not apply
        var data = StrongMomentumData();  // LatestZacks.NextEarningsDate = null

        var result = StockScoringEngine.Compute(data, DefaultOptions);

        result.InvestmentProfile.IsQuickWin.Should().BeTrue("no earnings date means no earnings risk");
    }

    // ── QuickWin: short interest cap ──────────────────────────────────────────────

    [Fact]
    public void QuickWin_HighShortInterest_DoesNotBlockQuickWin()
    {
        // High SI is now captured in the ShortPressure dimension — it does not gate QuickWin directly
        var data = StrongMomentumData();
        data.LatestTipRanks!.ShortInterestPercent = 0.25m;

        var result = StockScoringEngine.Compute(data, DefaultOptions);

        result.InvestmentProfile.IsQuickWin.Should().BeTrue("short interest is captured in ShortPressure dimension, not as a direct QuickWin gate");
    }

    // ── LongTerm: EPS beat streak gate ───────────────────────────────────────────

    [Fact]
    public void LongTerm_InsufficientEpsBeatStreak_NotLongTerm()
    {
        // Only 1 consecutive beat — below a configured 3-beat minimum
        var data = StrongFundamentalData() with
        {
            EarningsHistory =
            [
                new TipRanksEarningsRecord { FiscalYear = 2024, FiscalQuarter = 4, EpsSurprisePercent =  0.05 },
                new TipRanksEarningsRecord { FiscalYear = 2024, FiscalQuarter = 3, EpsSurprisePercent = -0.02 },
                new TipRanksEarningsRecord { FiscalYear = 2024, FiscalQuarter = 2, EpsSurprisePercent =  0.03 },
            ],
        };

        var options = new StockAnalysisOptions { LongTermMinEpsBeatStreak = 3 };
        var result = StockScoringEngine.Compute(data, options);

        result.InvestmentProfile.IsLongTermBuy.Should().BeFalse("streak=1 is below the configured minimum of 3");
    }

    [Fact]
    public void LongTerm_NoEarningsHistory_StreakGateSkipped()
    {
        // When no earnings data is available the streak check is skipped — quality signals alone are enough
        var data = StrongFundamentalData();  // no EarningsHistory set → empty list

        var result = StockScoringEngine.Compute(data, DefaultOptions);

        result.InvestmentProfile.IsLongTermBuy.Should().BeTrue("null streak means gate is skipped");
    }

    [Fact]
    public void LongTerm_FourConsecutiveBeats_Qualifies()
    {
        var data = StrongFundamentalData() with
        {
            EarningsHistory =
            [
                new TipRanksEarningsRecord { FiscalYear = 2024, FiscalQuarter = 4, EpsSurprisePercent = 0.08 },
                new TipRanksEarningsRecord { FiscalYear = 2024, FiscalQuarter = 3, EpsSurprisePercent = 0.05 },
                new TipRanksEarningsRecord { FiscalYear = 2024, FiscalQuarter = 2, EpsSurprisePercent = 0.04 },
                new TipRanksEarningsRecord { FiscalYear = 2024, FiscalQuarter = 1, EpsSurprisePercent = 0.03 },
            ],
        };

        var result = StockScoringEngine.Compute(data, DefaultOptions);

        result.InvestmentProfile.IsLongTermBuy.Should().BeTrue("streak=4 ≥ minimum of 3");
    }

    // ── MediumTerm: hedge-fund alternative gate ───────────────────────────────────

    [Fact]
    public void MediumTerm_HedgeFundAccumulating_SatisfiesSmartMoneyGate()
    {
        // Use strong momentum data to ensure conviction/growth/upside gates pass.
        // Weak insider activity forces the test to rely on HF accumulation for the smart-money gate.
        // Lower Overall threshold slightly: adding HedgeFundTrend creates a single-leaf Execution
        // dimension that drags the geometric mean; the threshold adjustment focuses the test on
        // the smart-money gate, not Overall magnitude.
        var data = StrongMomentumData() with
        {
            HedgeFundTrend =
            [
                new TipRanksHedgeFundActivity { Date = new DateOnly(2024, 12, 31), TotalShares = 800_000, SharesChange = 40_000 },
            ],
        };
        data.LatestTipRanks!.InsiderBuyCount3M = 1;
        data.LatestTipRanks!.InsiderSellCount3M = 3;
        data.LatestTipRanks!.InsiderBuyersCount3M = 1;
        data.LatestTipRanks!.InsiderSellersCount3M = 2;

        var options = new StockAnalysisOptions { MediumTermMinOverallScore = 55.0 };
        var result = StockScoringEngine.Compute(data, options);

        result.InvestmentProfile.IsMediumTermBuy.Should().BeTrue("HF accumulation satisfies smart-money gate");
    }

    // ── Helpers ───────────────────────────────────────────────────────────────────

    private static Stock SomeStock() => new() { Symbol = "TEST", Name = "Test Stock" };

    /// <summary>
    /// Fully-specified data that passes all QuickWin gates (no earnings risk, low SI).
    /// Momentum: RS=85, golden cross 5/5, Technical=75.
    /// Conviction: 14 buys / 2 holds / 1 sell, SmartScore=9.
    /// Sentiment: SmartScore=9, positive investor flows.
    /// </summary>
    private static StockAnalysisData StrongMomentumData() =>
        new()
        {
            Stock = SomeStock(),
            RsRating = 85.0,
            PriceHistory = [new StockPrice { Close = 130m }],
            TipRanksRatingHistory = [new TipRanksRating
            {
                AnalystBuyCount = 14,
                AnalystHoldCount = 2,
                AnalystSellCount = 1,
                AnalystConsensusLabel = "Strong Buy",
                AnalystPriceTarget = 160m,
                AnalystUpsidePercent = 0.25,
                ShortInterestPercent = 0.05m,
                TechnicalScore = 75,
                TechnicalMomentum12M = 0.30,
                TechnicalSma21 = 120.0,
                TechnicalSma50 = 110.0,
                TechnicalSma200 = 95.0,
                SmartScore = 9,
                NewsSentimentScore = 0.75,
                NewsBuzzRatio = 1.5,
                BloggerRatioPositive = 0.70,
                BloggerPositiveCount = 10,
                BloggerNegativeCount = 4,
                InvestorScore = 0.75,
                InvestorChange7Days = 0.02,
                InvestorChange30Days = 0.01,
                Pe = 18.0,
                PegRatio = 0.9,
                PriceToBook = 2.0,
                PriceToSales = 1.8,
                ReturnOnEquity = 24.0,
                FundamentalScore = 78.0,
                RevenueGrowth = 0.18,
                AiScore = 80,
                AiFinancialScore = 75,
                AiTechnicalScore = 70,
                AiValuationScore = 72,
                AiEarningsCallScore = 68,
                InsiderBuyCount3M = 5,
                InsiderSellCount3M = 1,
                InsiderBuyersCount3M = 3,
                InsiderSellersCount3M = 1,
            }],
            ZacksRatingHistory = [new ZacksRating
            {
                ZacksRank = 1,
                Last = 130m,
                EpsCurrentYearEstimate = 5.0m,
                EpsNextYearEstimate = 7.0m,
                EpsLatestSurprise = 0.5m,
                FiftyTwoWeekHigh = 160m,
                FiftyTwoWeekLow = 90m,
            }],
        };

    /// <summary>
    /// Passes all LongTerm fundamental/conviction gates (no EarningsHistory → streak skipped).
    /// </summary>
    private static StockAnalysisData StrongFundamentalData() =>
        new()
        {
            Stock = SomeStock(),
            RsRating = 60.0,
            PriceHistory = [new StockPrice { Close = 100m }],
            TipRanksRatingHistory = [new TipRanksRating
            {
                AnalystBuyCount = 10,
                AnalystHoldCount = 2,
                AnalystSellCount = 0,
                AnalystConsensusLabel = "Strong Buy",
                AnalystPriceTarget = 120m,
                AnalystUpsidePercent = 0.20,
                ShortInterestPercent = 0.08m,
                SmartScore = 8,
                AiScore = 75,
                AiFinancialScore = 70,
                AiTechnicalScore = 65,
                AiValuationScore = 68,
                AiEarningsCallScore = 62,
                TechnicalSma21 = 95.0,
                TechnicalSma50 = 90.0,
                TechnicalSma200 = 80.0,
                TechnicalScore = 65,
                Pe = 20.0,
                PegRatio = 1.0,
                PriceToBook = 2.5,
                PriceToSales = 2.0,
                ReturnOnEquity = 20.0,
                FundamentalScore = 75.0,
                RevenueGrowth = 0.15,
                NewsSentimentScore = 0.65,
                NewsBuzzRatio = 1.2,
                BloggerRatioPositive = 0.65,
                BloggerPositiveCount = 8,
                BloggerNegativeCount = 4,
                InvestorScore = 0.65,
                InvestorChange7Days = 0.01,
                InvestorChange30Days = 0.01,
                InsiderBuyCount3M = 4,
                InsiderSellCount3M = 1,
                InsiderBuyersCount3M = 3,
                InsiderSellersCount3M = 1,
            }],
            ZacksRatingHistory = [new ZacksRating
            {
                ZacksRank = 1,
                Last = 100m,
                EpsCurrentYearEstimate = 4.0m,
                EpsNextYearEstimate = 5.5m,
                EpsLatestSurprise = 0.3m,
                FiftyTwoWeekHigh = 120m,
                FiftyTwoWeekLow = 80m,
            }],
        };

    /// <summary>
    /// Passes all MediumTerm gates (solid overall, conviction, growth, analyst upside).
    /// Insider score may vary per test — hedge-fund gate is what's being isolated.
    /// </summary>
    private static StockAnalysisData SolidCatalystData() =>
        new()
        {
            Stock = SomeStock(),
            RsRating = 70.0,
            PriceHistory = [new StockPrice { Close = 110m }],
            TipRanksRatingHistory = [new TipRanksRating
            {
                AnalystBuyCount = 12,
                AnalystHoldCount = 3,
                AnalystSellCount = 1,
                AnalystConsensusLabel = "Strong Buy",
                AnalystPriceTarget = 135m,
                AnalystUpsidePercent = 0.23,
                ShortInterestPercent = 0.07m,
                SmartScore = 8,
                AiScore = 76,
                AiFinancialScore = 70,
                AiTechnicalScore = 68,
                AiValuationScore = 70,
                AiEarningsCallScore = 65,
                TechnicalSma21 = 105.0,
                TechnicalSma50 = 100.0,
                TechnicalSma200 = 90.0,
                TechnicalScore = 68,
                Pe = 20.0,
                PegRatio = 1.1,
                PriceToBook = 2.8,
                PriceToSales = 2.2,
                ReturnOnEquity = 18.0,
                FundamentalScore = 72.0,
                RevenueGrowth = 0.14,
                NewsSentimentScore = 0.68,
                NewsBuzzRatio = 1.3,
                BloggerRatioPositive = 0.62,
                BloggerPositiveCount = 9,
                BloggerNegativeCount = 5,
                InvestorScore = 0.70,
                InvestorChange7Days = 0.015,
                InvestorChange30Days = 0.01,
                InsiderBuyCount3M = 3,
                InsiderSellCount3M = 1,
                InsiderBuyersCount3M = 2,
                InsiderSellersCount3M = 1,
            }],
            ZacksRatingHistory = [new ZacksRating
            {
                ZacksRank = 1,
                Last = 110m,
                EpsCurrentYearEstimate = 4.5m,
                EpsNextYearEstimate = 6.0m,
                EpsLatestSurprise = 0.4m,
                FiftyTwoWeekHigh = 140m,
                FiftyTwoWeekLow = 85m,
            }],
        };
}
