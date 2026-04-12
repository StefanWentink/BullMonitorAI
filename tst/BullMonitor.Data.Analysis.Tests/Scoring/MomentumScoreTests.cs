using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Configuration;
using BullMonitor.Data.Analysis.Services;
using FluentAssertions;
using Xunit;

namespace BullMonitor.Data.Analysis.Tests.Scoring;

/// <summary>
/// Unit tests for the Momentum scoring dimension in <see cref="StockScoringEngine"/>.
///
/// Leaf weights (total 1.87 when all present):
///   RsRating             = 0.40  (configurable, default)
///   SmaPosition          = 0.50  (golden-cross check: 5 pts max)
///   TechnicalScore       = 0.40
///   FiftyTwoWeekRange    = 0.20
///   InvestorChange7d     = 0.15
///   InvestorChange30d    = 0.12
///   InvestorAcceleration = 0.10
///
/// RS-only coverage: covered=0.40, missingFraction=1.47/1.87=0.786
///   mult = 1 − 0.786^1.5 ≈ 0.303
///
/// SMA-only coverage: covered=0.50, missingFraction=1.37/1.87=0.733
///   mult = 1 − 0.733^1.5 ≈ 0.373
/// </summary>
public sealed class MomentumScoreTests
{
    private static readonly StockAnalysisOptions DefaultOptions = new();

    private static Stock SomeStock() => new() { Symbol = "TEST", Name = "Test Stock" };

    // ── Null guard ────────────────────────────────────────────────────────────────

    [Fact]
    public void AllNull_ReturnsMomentumNull()
    {
        var data = new StockAnalysisData { Stock = SomeStock() };

        var momentum = Dimension(data);

        momentum.Should().BeNull();
    }

    // ── RS Rating (single-leaf coverage) ─────────────────────────────────────────

    [Theory]
    [InlineData(90, 27.2)]   // rsScore=0.8485 → leaf=84.8; norm=84.8; mult≈0.303 → 84.8×0.303
    [InlineData(50, 15.0)]   // rsScore=0.4949 → leaf=49.5; norm=49.5; mult≈0.303 → 49.5×0.303
    [InlineData(10,  2.8)]   // rsScore=0.0909 → leaf=9.1;  norm=9.1;  mult≈0.303 → 9.1×0.303
    public void RsRatingOnly_ReturnsExpectedScore(double rsRating, double expected)
    {
        var data = new StockAnalysisData { Stock = SomeStock(), RsRating = rsRating };

        Dimension(data)!.Value.Should().BeApproximately(expected, precision: 0.3);
    }

    [Fact]
    public void RsRating_HigherPercentile_ScoresHigher()
    {
        var data90 = new StockAnalysisData { Stock = SomeStock(), RsRating = 90.0 };
        var data50 = new StockAnalysisData { Stock = SomeStock(), RsRating = 50.0 };
        var data10 = new StockAnalysisData { Stock = SomeStock(), RsRating = 10.0 };

        var s90 = Dimension(data90)!.Value;
        var s50 = Dimension(data50)!.Value;
        var s10 = Dimension(data10)!.Value;

        s90.Should().BeGreaterThan(s50);
        s50.Should().BeGreaterThan(s10);
    }

    // ── SMA alignment (golden-cross / death-cross) ───────────────────────────────

    [Fact]
    public void GoldenCross_PriceAboveAllSmas_ScoresHigherThanDeathCross()
    {
        // Golden cross: price > SMA21 > SMA50 > SMA200 — all 5 points
        var golden = DataWithSmaOnly(price: 200m, sma21: 150.0, sma50: 120.0, sma200: 100.0);

        // Death cross: SMA200 > SMA50 > SMA21 > price — 0 points
        var death = DataWithSmaOnly(price: 80m, sma21: 100.0, sma50: 120.0, sma200: 150.0);

        Dimension(golden)!.Value.Should().BeGreaterThan(Dimension(death)!.Value);
    }

    [Fact]
    public void GoldenCross_AllFivePoints_ReturnsExpectedScore()
    {
        // 5/5 points → smaScore=1.0 → leaf=100; covered=0.50; mult≈0.373 → 100×0.373=37.3
        var data = DataWithSmaOnly(price: 200m, sma21: 150.0, sma50: 120.0, sma200: 100.0);

        Dimension(data)!.Value.Should().BeApproximately(37.3, precision: 0.3);
    }

    [Fact]
    public void DeathCross_ZeroPoints_ReturnsZeroScore()
    {
        // 0/5 points → smaScore=0.0 → leaf=0 → normalizedScore=0 → score=0
        var data = DataWithSmaOnly(price: 80m, sma21: 100.0, sma50: 120.0, sma200: 150.0);

        // Dimension still exists (SMA leaf has value=0.0), but score=0
        Dimension(data).Should().HaveValue();
        Dimension(data)!.Value.Should().BeApproximately(0.0, precision: 0.01);
    }

    [Fact]
    public void PartialGoldenCross_PriceAboveSma200Only_ScoresIntermediate()
    {
        // Price > SMA200 (1pt), SMA50 > SMA200 (1pt), others fail — 2/5 pts
        // 3 SMAs all present: count=5, points=2, smaScore=0.40
        var data = DataWithSmaOnly(price: 105m, sma21: 120.0, sma50: 110.0, sma200: 100.0);

        var golden = DataWithSmaOnly(price: 200m, sma21: 150.0, sma50: 120.0, sma200: 100.0);

        Dimension(golden)!.Value.Should().BeGreaterThan(Dimension(data)!.Value);
    }

    // ── Combined RS + SMA ─────────────────────────────────────────────────────────

    [Fact]
    public void CombinedRsAndSma_ScoresHigherThanEitherAlone()
    {
        var rsOnly = new StockAnalysisData { Stock = SomeStock(), RsRating = 80.0 };
        var smaOnly = DataWithSmaOnly(price: 200m, sma21: 150.0, sma50: 120.0, sma200: 100.0);
        var combined = new StockAnalysisData
        {
            Stock = SomeStock(),
            RsRating = 80.0,
            LatestPrice = new StockPrice { Close = 200m },
            LatestTipRanks = new TipRanksRating
            {
                TechnicalSma21 = 150.0, TechnicalSma50 = 120.0, TechnicalSma200 = 100.0,
            },
        };

        var scoreCombined = Dimension(combined)!.Value;
        scoreCombined.Should().BeGreaterThan(Dimension(rsOnly)!.Value);
        scoreCombined.Should().BeGreaterThan(Dimension(smaOnly)!.Value);
    }

    // ── Investor flows ────────────────────────────────────────────────────────────

    [Fact]
    public void InvestorChange7d_PositiveFlow_ScoresHigherThanNegative()
    {
        var positive = DataWithFlows(change7d: 0.04, change30d: 0.0);
        var negative = DataWithFlows(change7d: -0.04, change30d: 0.0);

        Dimension(positive)!.Value.Should().BeGreaterThan(Dimension(negative)!.Value);
    }

    [Fact]
    public void InvestorAcceleration_HigherThan30d_ScoresHigher()
    {
        // Acceleration = 7d change - 30d change — positive means increasing buy rate
        var accelerating = DataWithFlows(change7d: 0.03, change30d: 0.01);
        var decelerating = DataWithFlows(change7d: 0.01, change30d: 0.03);

        Dimension(accelerating)!.Value.Should().BeGreaterThan(Dimension(decelerating)!.Value);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────────

    private static double? Dimension(StockAnalysisData data, StockAnalysisOptions? options = null) =>
        StockScoringEngine.Compute(data, options ?? DefaultOptions)
            .Dimensions.FirstOrDefault(d => d.Name == "Momentum")?.Score;

    private static StockAnalysisData DataWithSmaOnly(
        decimal price, double sma21, double sma50, double sma200) =>
        new()
        {
            Stock = SomeStock(),
            LatestPrice = new StockPrice { Close = price },
            LatestTipRanks = new TipRanksRating
            {
                TechnicalSma21 = sma21,
                TechnicalSma50 = sma50,
                TechnicalSma200 = sma200,
            },
        };

    private static StockAnalysisData DataWithFlows(double change7d, double change30d) =>
        new()
        {
            Stock = SomeStock(),
            LatestTipRanks = new TipRanksRating
            {
                InvestorChange7Days = change7d,
                InvestorChange30Days = change30d,
            },
        };
}
