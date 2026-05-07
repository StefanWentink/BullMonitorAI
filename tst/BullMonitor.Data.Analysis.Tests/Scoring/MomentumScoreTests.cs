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
/// Leaf weights (total 1.60 when all present):
///   RsRating       = 0.40  (configurable via RsMomentumWeight, default)
///   TrendAlignment = 0.45  (SMA-200 ×2, SMA-50, SMA-21, two golden-cross, two 52W-high pts)
///   TechnicalScore = 0.30
///   Momentum12M    = 0.25
///   SmartMoneyFlow = 0.20
///
/// RS-only coverage: covered=0.40, missingFraction=1.20/1.60=0.75
///   mult = 1 − 0.75^1.5 ≈ 0.3505
///
/// TrendAlignment-only coverage: covered=0.45, missingFraction=1.15/1.60=0.71875
///   mult = 1 − 0.71875^1.5 ≈ 0.3906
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
    [InlineData(90, 29.8)]   // rsScore=0.8990 → leaf=89.9; covered=0.40 of 1.70 → mult≈0.331 → 29.8
    [InlineData(50, 16.4)]   // rsScore=0.4949 → leaf=49.5; covered=0.40 of 1.70 → mult≈0.331 → 16.4
    [InlineData(10, 3.2)]   // rsScore=0.0909 → leaf= 9.1; covered=0.40 of 1.70 → mult≈0.331 →  3.2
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
        // SMA-200 ×2 (2pt) + SMA-50 (1pt) + SMA-21 (1pt) + GC21>50 (1pt) + GC50>200 (1pt) = 6/6 pts → trendScore=1.0
        // No ZacksRating → no 52W-high pts; covered=0.45 of 1.70 → mult≈0.369 → 100×0.369=36.9
        var data = DataWithSmaOnly(price: 200m, sma21: 150.0, sma50: 120.0, sma200: 100.0);

        Dimension(data)!.Value.Should().BeApproximately(36.9, precision: 0.3);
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
            PriceHistory = [new StockPrice { Close = 200m }],
            TipRanksRatingHistory = [new TipRanksRating
            {
                TechnicalSma21 = 150.0, TechnicalSma50 = 120.0, TechnicalSma200 = 100.0,
            }],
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
        // SmartMoneyFlow = 7d*0.60 + 30d*0.40 — higher 7d weight means acceleration shows up
        // accelerating: 7d=0.03, 30d=0.01  → flow = 0.8*0.60 + 0.6*0.40 = 0.72
        // decelerating: 7d=0.01, 30d=0.03  → flow = 0.6*0.60 + 0.8*0.40 = 0.68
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
            PriceHistory = [new StockPrice { Close = price }],
            TipRanksRatingHistory = [new TipRanksRating
            {
                TechnicalSma21 = sma21,
                TechnicalSma50 = sma50,
                TechnicalSma200 = sma200,
            }],
        };

    private static StockAnalysisData DataWithFlows(double change7d, double change30d) =>
        new()
        {
            Stock = SomeStock(),
            TipRanksRatingHistory = [new TipRanksRating
            {
                InvestorChange7Days = change7d,
                InvestorChange30Days = change30d,
            }],
        };
}
