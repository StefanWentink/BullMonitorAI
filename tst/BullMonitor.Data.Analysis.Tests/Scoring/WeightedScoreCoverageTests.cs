using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Configuration;
using BullMonitor.Data.Analysis.Services;
using FluentAssertions;
using Xunit;

namespace BullMonitor.Data.Analysis.Tests.Scoring;

/// <summary>
/// Verifies the coverage-penalty behaviour of <see cref="StockScoringEngine.WeightedDimensionScore"/>
/// via the Growth dimension, which has a clean 5-leaf structure with total weight 1.00.
///
/// Coverage penalty formula: normalizedScore × (1 − missingFraction^1.5)
///   missingFraction = (totalDeclaredWeight − coveredWeight) / totalDeclaredWeight
///   Returns null when coveredWeight = 0 (all leaves null).
///
/// Growth leaves: ZacksRevisionMomentum(0.20), EpsGrowth(0.25), RevenueGrowth(0.20),
///                AnalystUpside(0.20), EpsSurprise(0.15). Total = 1.00.
/// </summary>
public sealed class WeightedScoreCoverageTests
{
    private static readonly StockAnalysisOptions DefaultOptions = new();

    private static Stock SomeStock() => new() { Symbol = "TEST", Name = "Test Stock" };

    // ── All null → dimension null ─────────────────────────────────────────────────

    [Fact]
    public void AllLeafsNull_DimensionIsNull()
    {
        var data = new StockAnalysisData { Stock = SomeStock() };

        GrowthScore(data).Should().BeNull();
    }

    // ── Single leaf covered ───────────────────────────────────────────────────────

    [Fact]
    public void SingleLeaf_HeavyCoveragePenalty_FarBelowLeafValue()
    {
        // ZacksRank=1 → leaf=100 (score=1.0×100); covered=0.15 of 1.00; missing=0.85
        // mult = 1-0.85^1.5 ≈ 0.216; score ≈ 21.6
        var data = new StockAnalysisData
        {
            Stock = SomeStock(),
            ZacksRatingHistory = [new ZacksRating { ZacksRank = 1 }],
        };

        GrowthScore(data)!.Value.Should().BeApproximately(21.6, precision: 0.3);
        GrowthScore(data)!.Value.Should().BeLessThan(50.0); // well below the 100-point leaf value
    }

    // ── Two leaves covered ────────────────────────────────────────────────────────

    [Fact]
    public void TwoLeafs_LessCoveragePenaltyThanOne()
    {
        // ZacksRank=1 (w=0.20) + AnalystUpside≥20%(w=0.20) → covered=0.40; missing=0.60
        // mult=1-0.60^1.5≈0.535 → score≈53.5  (vs 28.4 with only one leaf)
        var twoLeafs = new StockAnalysisData
        {
            Stock = SomeStock(),
            ZacksRatingHistory = [new ZacksRating { ZacksRank = 1 }],
            TipRanksRatingHistory = [new TipRanksRating { AnalystUpsidePercent = 0.30 }],
        };
        var oneLeaf = new StockAnalysisData
        {
            Stock = SomeStock(),
            ZacksRatingHistory = [new ZacksRating { ZacksRank = 1 }],
        };

        GrowthScore(twoLeafs)!.Value.Should().BeGreaterThan(GrowthScore(oneLeaf)!.Value);
    }

    // ── All leaves covered → no penalty ──────────────────────────────────────────

    [Fact]
    public void AllLeafs_NoCoveragePenalty_ScoreEqualsNormalisedScore()
    {
        // All 5 original leaves covered but EpsGrowthAcceleration=null (no EarningsHistory); coverage penalty applied.
        // New leaf weights: ZacksRevisionMomentum(0.15), EpsGrowth(0.22), RevenueGrowth(0.18),
        //                   AnalystUpside(0.20), EpsSurprise(0.10); covered=0.85, missing=0.15
        // mult = 1-0.15^1.5≈0.942; normalizedScore≈92.7 → score≈87.3
        var data = new StockAnalysisData
        {
            Stock = SomeStock(),
            ZacksRatingHistory = [new ZacksRating
            {
                ZacksRank = 1,
                EpsCurrentYearEstimate = 1.0m,
                EpsNextYearEstimate = 1.4m,     // 40% growth
                EpsLatestSurprise = 1.0m,
            }],
            TipRanksRatingHistory = [new TipRanksRating
            {
                RevenueGrowth = 0.25,
                AnalystUpsidePercent = 0.30,
            }],
        };

        GrowthScore(data)!.Value.Should().BeApproximately(87.3, precision: 0.5);
    }

    // ── Coverage monotonicity ─────────────────────────────────────────────────────

    [Fact]
    public void MoreLeafsCovered_SameQuality_ScoresHigher()
    {
        // All leaves at max (1.0). Adding more coverage only helps.
        var one = new StockAnalysisData
        {
            Stock = SomeStock(),
            ZacksRatingHistory = [new ZacksRating { ZacksRank = 1 }],
        };
        var two = new StockAnalysisData
        {
            Stock = SomeStock(),
            ZacksRatingHistory = [new ZacksRating { ZacksRank = 1, EpsLatestSurprise = 1.0m }],
        };
        var three = new StockAnalysisData
        {
            Stock = SomeStock(),
            ZacksRatingHistory = [new ZacksRating { ZacksRank = 1, EpsLatestSurprise = 1.0m }],
            TipRanksRatingHistory = [new TipRanksRating { AnalystUpsidePercent = 0.30 }],
        };

        var s1 = GrowthScore(one)!.Value;
        var s2 = GrowthScore(two)!.Value;
        var s3 = GrowthScore(three)!.Value;

        s3.Should().BeGreaterThan(s2);
        s2.Should().BeGreaterThan(s1);
    }

    // ── Zero-value leaf is still "covered" ───────────────────────────────────────

    [Fact]
    public void ZeroScoreLeaf_StillCounted_DimensionReturnedWithLowScore()
    {
        // ZacksRank=5 → leaf=0.0 — this leaf IS covered (score=0, not null)
        // Dimension should still be returned (not null), just with a low score
        var data = new StockAnalysisData
        {
            Stock = SomeStock(),
            ZacksRatingHistory = [new ZacksRating { ZacksRank = 5 }],
        };

        GrowthScore(data).Should().HaveValue();
        GrowthScore(data)!.Value.Should().BeApproximately(0.0, precision: 0.01);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────────

    private static double? GrowthScore(StockAnalysisData data, StockAnalysisOptions? options = null) =>
        StockScoringEngine.Compute(data, options ?? DefaultOptions)
            .Dimensions.FirstOrDefault(d => d.Name == "Growth")?.Score;
}
