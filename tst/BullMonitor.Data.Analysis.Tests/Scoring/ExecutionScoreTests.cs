using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Configuration;
using BullMonitor.Data.Analysis.Services;
using FluentAssertions;
using Xunit;

namespace BullMonitor.Data.Analysis.Tests.Scoring;

/// <summary>
/// Unit tests for the Execution dimension, focusing on the PtRevisionVelocity leaf.
///
/// Execution leaf weights (total 1.00):
///   EpsBeatStreak        = 0.35
///   RevenueBeatStreak    = 0.15
///   PtRevisionVelocity   = 0.25
///   HedgeFundAccumulation= 0.15
///   OptionsSentiment     = 0.10
///
/// Tests isolate the PT revision signal by providing only RecentAnalystRatings
/// (no EarningsHistory, HedgeFundTrend, or OptionsFlow), so the execution score
/// equals: PtRevisionVelocity_leaf × 100 × coverageMultiplier(0.25 of 1.00).
///
/// Coverage multiplier when only PtRevision present:
///   missingFraction = 0.75 → multiplier = 1 − 0.75^1.5 ≈ 0.3505
///
/// Example derivation — 3 analysts, all raise from 100→120 (+20%), successRate=0.7:
///   composite   = 0.20
///   normalized  = (0.20 + 0.30) / 0.60 = 0.833  →  curve → 1.0  →  leaf = 100
///   exec score  = 100 × 0.3505 ≈ 35.1
/// </summary>
public sealed class ExecutionScoreTests
{
    private static readonly StockAnalysisOptions DefaultOptions = new();

    private static Stock SomeStock() => new() { Symbol = "TEST", Name = "Test Stock" };

    /// <summary>
    /// Builds a fresh analyst rating for use in tests.
    /// Default: 30 days ago, successRate 0.7, +20 % PT raise.
    /// </summary>
    private static TipRanksAnalystRating Rating(
        decimal prev,
        decimal curr,
        double? successRate = 0.7,
        int daysAgo = 30) =>
        new()
        {
            NewRating = "buy",
            RatingDate = DateOnly.FromDateTime(DateTime.Today).AddDays(-daysAgo),
            PreviousPriceTarget = prev,
            PriceTarget = curr,
            AnalystSuccessRate = successRate,
        };

    private static double? Dimension(StockAnalysisData data, StockAnalysisOptions? options = null) =>
        StockScoringEngine.Compute(data, options ?? DefaultOptions)
            .Dimensions.FirstOrDefault(d => d.Name == "Execution")?.Score;

    // ── Null / empty guards ───────────────────────────────────────────────────────

    [Fact]
    public void EmptyRatings_ReturnsNull()
    {
        var data = new StockAnalysisData { Stock = SomeStock() };

        Dimension(data).Should().BeNull();
    }

    [Fact]
    public void RatingsWithoutPriceTarget_ReturnsNull()
    {
        // Ratings exist but none have PT data — denominator stays zero.
        var data = new StockAnalysisData
        {
            Stock = SomeStock(),
            RecentAnalystRatings =
            [
                new() { NewRating = "buy", RatingDate = DateOnly.FromDateTime(DateTime.Today).AddDays(-10) },
                new() { NewRating = "buy", RatingDate = DateOnly.FromDateTime(DateTime.Today).AddDays(-20), PriceTarget = 120m },
            ],
        };

        Dimension(data).Should().BeNull();
    }

    [Fact]
    public void AllRatingsOutsideWindow_ReturnsNull()
    {
        var options = new StockAnalysisOptions { PtRevisionWindowDays = 90 };
        var data = new StockAnalysisData
        {
            Stock = SomeStock(),
            RecentAnalystRatings =
            [
                Rating(prev: 100m, curr: 120m, daysAgo: 100),
                Rating(prev: 100m, curr: 115m, daysAgo: 110),
                Rating(prev: 100m, curr: 105m, daysAgo: 120),
            ],
        };

        Dimension(data, options).Should().BeNull();
    }

    // ── Date window boundary ──────────────────────────────────────────────────────

    [Fact]
    public void MixOfFreshAndStale_OnlyFreshContributeToScore()
    {
        // Stale ratings are all cuts; fresh rating is a raise.
        // Without date filtering the net signal would be negative; with filtering it is positive.
        var options = new StockAnalysisOptions { PtRevisionWindowDays = 90 };
        var data = new StockAnalysisData
        {
            Stock = SomeStock(),
            RecentAnalystRatings =
            [
                Rating(prev: 100m, curr: 120m, daysAgo: 30),   // fresh raise
                Rating(prev: 100m, curr: 80m,  daysAgo: 100),  // stale cut — excluded
                Rating(prev: 100m, curr: 75m,  daysAgo: 120),  // stale cut — excluded
            ],
        };

        var freshOnlyData = new StockAnalysisData
        {
            Stock = SomeStock(),
            RecentAnalystRatings = [Rating(prev: 100m, curr: 120m, daysAgo: 30)],
        };

        // Both should score identically — the stale cuts must have been excluded.
        Dimension(data, options).Should().BeApproximately(Dimension(freshOnlyData, options)!.Value, precision: 0.1);
    }

    // ── Direction: raises vs. cuts ────────────────────────────────────────────────

    [Fact]
    public void AllRaises_ScoresHigherThanAllCuts()
    {
        var raises = new StockAnalysisData
        {
            Stock = SomeStock(),
            RecentAnalystRatings =
            [
                Rating(prev: 100m, curr: 120m),
                Rating(prev: 100m, curr: 118m),
                Rating(prev: 100m, curr: 115m),
            ],
        };
        var cuts = new StockAnalysisData
        {
            Stock = SomeStock(),
            RecentAnalystRatings =
            [
                Rating(prev: 100m, curr: 80m),
                Rating(prev: 100m, curr: 82m),
                Rating(prev: 100m, curr: 85m),
            ],
        };

        Dimension(raises)!.Value.Should().BeGreaterThan(Dimension(cuts)!.Value);
    }

    // ── Magnitude: larger PT changes score higher ─────────────────────────────────

    [Fact]
    public void LargeRaises_ScoreHigherThanSmallRaises()
    {
        var large = new StockAnalysisData
        {
            Stock = SomeStock(),
            RecentAnalystRatings =
            [
                Rating(prev: 100m, curr: 125m),  // +25 %
                Rating(prev: 100m, curr: 122m),
            ],
        };
        var small = new StockAnalysisData
        {
            Stock = SomeStock(),
            RecentAnalystRatings =
            [
                Rating(prev: 100m, curr: 103m),  // +3 %
                Rating(prev: 100m, curr: 104m),
            ],
        };

        Dimension(large)!.Value.Should().BeGreaterThan(Dimension(small)!.Value);
    }

    // ── Analyst quality weighting ─────────────────────────────────────────────────

    [Fact]
    public void HighQualityBullBeatsLowQualityBull_WhenBearIsLowQuality()
    {
        // High-quality bull (success=0.9) vs. low-quality bear (success=0.2).
        // Quality weighting should pull the score toward the high-quality signal.
        var qualityWeighted = new StockAnalysisData
        {
            Stock = SomeStock(),
            RecentAnalystRatings =
            [
                Rating(prev: 100m, curr: 120m, successRate: 0.9),  // strong analyst raises
                Rating(prev: 100m, curr: 80m,  successRate: 0.2),  // weak analyst cuts
            ],
        };

        // Unweighted (equal quality 0.5) — the two signals would cancel to neutral.
        var equalWeight = new StockAnalysisData
        {
            Stock = SomeStock(),
            RecentAnalystRatings =
            [
                Rating(prev: 100m, curr: 120m, successRate: 0.5),
                Rating(prev: 100m, curr: 80m,  successRate: 0.5),
            ],
        };

        Dimension(qualityWeighted)!.Value.Should().BeGreaterThan(Dimension(equalWeight)!.Value);
    }

    [Fact]
    public void EqualQualityOppositeDirections_ScoresApproximatelyNeutral()
    {
        // One raise and one cut of equal magnitude and equal analyst quality → net neutral.
        var data = new StockAnalysisData
        {
            Stock = SomeStock(),
            RecentAnalystRatings =
            [
                Rating(prev: 100m, curr: 120m, successRate: 0.7),
                Rating(prev: 100m, curr: 80m,  successRate: 0.7),
            ],
        };

        // composite=0.0 → normalized=0.50; PtRevisionVelocity PL between (0.45,0.55)-(0.55,0.70): t=0.50 → 0.625 → leaf=62.5
        // coveredWeight=0.25 (PtRevision only); missingFraction=0.75; mult=1−0.75^1.5≈0.350
        // exec ≈ 62.5 × 0.350 ≈ 21.9
        Dimension(data)!.Value.Should().BeApproximately(21.9, precision: 1.0);
    }

    // ── Approximate absolute scores (validates curve thresholds) ─────────────────

    [Theory]
    //  avg raise +20% → composite=0.20 → normalized=0.833 → PL between (0.75,1.00)-(1.00,1.00) → leaf=100 → exec≈35.1
    [InlineData(120, 35.1)]
    //  avg raise +5%  → composite=0.05 → normalized=0.583 → PL between (0.55,0.70)-(0.65,0.85): t=0.33 → 0.750 → leaf=75 → exec≈26.3
    [InlineData(105, 26.3)]
    public void AllRaisesToTarget_ExecutionApproximatesExpected(int target, double expected)
    {
        var data = new StockAnalysisData
        {
            Stock = SomeStock(),
            RecentAnalystRatings =
            [
                Rating(prev: 100m, curr: (decimal)target, successRate: 0.7, daysAgo: 20),
                Rating(prev: 100m, curr: (decimal)target, successRate: 0.7, daysAgo: 25),
                Rating(prev: 100m, curr: (decimal)target, successRate: 0.7, daysAgo: 30),
            ],
        };

        Dimension(data)!.Value.Should().BeApproximately(expected, precision: 1.5);
    }
}
