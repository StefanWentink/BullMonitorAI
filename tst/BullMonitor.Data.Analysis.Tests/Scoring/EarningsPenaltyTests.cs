using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Configuration;
using BullMonitor.Data.Analysis.Services;
using FluentAssertions;
using Xunit;

namespace BullMonitor.Data.Analysis.Tests.Scoring;

/// <summary>
/// Unit tests for the earnings risk penalty applied to the Overall score.
///
/// Penalty formula: score × (1 − EarningsMaxPenaltyPct × fraction²)
///   where fraction = (window − daysUntilEarnings) / window
///
/// Defaults: EarningsRiskWindowDays=14, EarningsMaxPenaltyPct=0.50
///   day 0  (eve):    fraction=1.0  → penalty=0.50 → score×0.50
///   day 1:           fraction=13/14≈0.929 → penalty≈0.432 → score×0.568
///   day 7:           fraction=7/14=0.5    → penalty=0.125 → score×0.875
///   day 14 (edge):   fraction=0.0         → penalty=0     → no penalty
///   day 15 or null:  outside window       → no penalty
///
/// Only applied to the Overall dimension — individual dimension scores are unchanged.
/// </summary>
public sealed class EarningsPenaltyTests
{
    private static readonly StockAnalysisOptions DefaultOptions = new();

    private static Stock SomeStock() => new() { Symbol = "TEST", Name = "Test Stock" };

    // ── No penalty scenarios ──────────────────────────────────────────────────────

    [Fact]
    public void NoEarningsDate_NoPenalty()
    {
        var noEarnings = GoodStockData(nextEarningsDate: null);
        var farEarnings = GoodStockData(nextEarningsDate: DateOnly.FromDateTime(DateTime.Today).AddDays(30));

        var noEarningsOverall = OverallScore(noEarnings);
        var farEarningsOverall = OverallScore(farEarnings);

        noEarningsOverall.Should().HaveValue();
        farEarningsOverall.Should().HaveValue();
        noEarningsOverall!.Value.Should().BeApproximately(farEarningsOverall!.Value, precision: 0.15);
    }

    [Fact]
    public void EarningsAtWindowEdge_NoPenaltyApplied()
    {
        // Exactly at window (day 14): fraction=0.0 → penalty=0
        var atEdge = GoodStockData(nextEarningsDate: DateOnly.FromDateTime(DateTime.Today).AddDays(14));
        var outside = GoodStockData(nextEarningsDate: null);

        OverallScore(atEdge)!.Value.Should()
            .BeApproximately(OverallScore(outside)!.Value, precision: 0.15);
    }

    // ── Penalty ordering ─────────────────────────────────────────────────────────

    [Fact]
    public void EarningsPenalty_CloserToEarnings_LowerOverallScore()
    {
        var outside = GoodStockData(nextEarningsDate: DateOnly.FromDateTime(DateTime.Today).AddDays(30));
        var midWindow = GoodStockData(nextEarningsDate: DateOnly.FromDateTime(DateTime.Today).AddDays(7));
        var eve = GoodStockData(nextEarningsDate: DateOnly.FromDateTime(DateTime.Today));

        var scoreOutside = OverallScore(outside)!.Value;
        var scoreMid = OverallScore(midWindow)!.Value;
        var scoreEve = OverallScore(eve)!.Value;

        scoreOutside.Should().BeGreaterThan(scoreMid);
        scoreMid.Should().BeGreaterThan(scoreEve);
    }

    // ── Quadratic taper at day 7 ──────────────────────────────────────────────────

    [Fact]
    public void EarningsDay7_QuadraticTaper_ReducesByExpectedFraction()
    {
        // day 7: fraction=0.5, penalty=0.5×0.25=0.125 → score×0.875
        var base_ = GoodStockData(nextEarningsDate: null);
        var day7 = GoodStockData(nextEarningsDate: DateOnly.FromDateTime(DateTime.Today).AddDays(7));

        var baseScore = OverallScore(base_)!.Value;
        var expected = Math.Round(baseScore * 0.875, 1);
        var actual = OverallScore(day7)!.Value;

        actual.Should().BeApproximately(expected, precision: 0.3);
    }

    // ── Eve maximum penalty ───────────────────────────────────────────────────────

    [Fact]
    public void EarningsEve_HalfScorePenalty()
    {
        // day 0: fraction=1.0, penalty=0.50×1.0=0.50 → score×0.50
        var base_ = GoodStockData(nextEarningsDate: null);
        var eve = GoodStockData(nextEarningsDate: DateOnly.FromDateTime(DateTime.Today));

        var baseScore = OverallScore(base_)!.Value;
        var expected = Math.Round(baseScore * 0.50, 1);
        var actual = OverallScore(eve)!.Value;

        actual.Should().BeApproximately(expected, precision: 0.3);
    }

    // ── Only Overall is penalised ─────────────────────────────────────────────────

    [Fact]
    public void EarningsPenalty_OnlyAffectsOverall_NotIndividualDimensions()
    {
        var eve = GoodStockData(nextEarningsDate: DateOnly.FromDateTime(DateTime.Today));
        var noPenalty = GoodStockData(nextEarningsDate: null);

        var result = StockScoringEngine.Compute(eve, DefaultOptions);
        var resultBase = StockScoringEngine.Compute(noPenalty, DefaultOptions);

        var overall = result.Dimensions.FirstOrDefault(d => d.Name == "Overall")?.Score;
        var overallBase = resultBase.Dimensions.FirstOrDefault(d => d.Name == "Overall")?.Score;
        var growth = result.Dimensions.FirstOrDefault(d => d.Name == "Growth")?.Score;
        var growthBase = resultBase.Dimensions.FirstOrDefault(d => d.Name == "Growth")?.Score;

        // Overall is penalised
        overall.Should().BeLessThan(overallBase!.Value);

        // Growth is unchanged
        growth.Should().BeApproximately(growthBase!.Value, precision: 0.01);
    }

    // ── Configurable window and max penalty ──────────────────────────────────────

    [Fact]
    public void CustomWindow_ShorterWindow_NoPenaltyFurtherOut()
    {
        var shortWindow = new StockAnalysisOptions { EarningsRiskWindowDays = 5 };

        // 7 days out: within default window (14) but outside short window (5)
        var data = GoodStockData(nextEarningsDate: DateOnly.FromDateTime(DateTime.Today).AddDays(7));
        var dataBase = GoodStockData(nextEarningsDate: null);

        var penalised = OverallScore(data, shortWindow)!.Value;
        var base_ = OverallScore(dataBase, shortWindow)!.Value;

        // 7 days > 5-day window → no penalty → same as base
        penalised.Should().BeApproximately(base_, precision: 0.15);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────────

    private static double? OverallScore(StockAnalysisData data, StockAnalysisOptions? options = null) =>
        StockScoringEngine.Compute(data, options ?? DefaultOptions)
            .Dimensions.FirstOrDefault(d => d.Name == "Overall")?.Score;

    /// <summary>
    /// A stock with enough data to generate a meaningful Overall score:
    /// TipRanks conviction + Zacks growth revision, varying earnings date.
    /// </summary>
    private static StockAnalysisData GoodStockData(DateOnly? nextEarningsDate) =>
        new()
        {
            Stock = SomeStock(),
            TipRanksRatingHistory = [new TipRanksRating
            {
                AnalystBuyCount = 12,
                AnalystHoldCount = 2,
                AnalystSellCount = 1,
                AnalystConsensusLabel = "Strong Buy",
                SmartScore = 8,
                AiScore = 75,
            }],
            ZacksRatingHistory = [new ZacksRating
            {
                ZacksRank = 1,
                NextEarningsDate = nextEarningsDate,
            }],
        };
}
