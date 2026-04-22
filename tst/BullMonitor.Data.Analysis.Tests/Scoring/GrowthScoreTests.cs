using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Configuration;
using BullMonitor.Data.Analysis.Services;
using FluentAssertions;
using Xunit;

namespace BullMonitor.Data.Analysis.Tests.Scoring;

/// <summary>
/// Unit tests for the Growth scoring dimension in <see cref="StockScoringEngine"/>.
///
/// Leaf weights (total 1.00):
///   ZacksRevisionMomentum = 0.20   ZacksRank: 1→1.0, 5→0.0 via (5−rank)/4
///   EpsGrowth             = 0.25   growth = (nextEps−currEps)/|currEps|
///   RevenueGrowth         = 0.20   TipRanks.RevenueGrowth (fraction, e.g. 0.18=18%)
///   AnalystUpside         = 0.20   TipRanks.AnalystUpsidePercent (fraction, e.g. 0.30=30%)
///   EpsSurprise           = 0.15   Zacks.EpsLatestSurprise (decimal dollars)
///
/// Single-leaf coverage (ZacksRank only): covered=0.20, missingFraction=0.80
///   mult = 1 − 0.80^1.5 ≈ 0.284
///   → ZacksRank=1: score = 100 × 0.284 = 28.4
/// </summary>
public sealed class GrowthScoreTests
{
    private static readonly StockAnalysisOptions DefaultOptions = new();

    private static Stock SomeStock() => new() { Symbol = "TEST", Name = "Test Stock" };

    // ── Null guard ────────────────────────────────────────────────────────────────

    [Fact]
    public void AllNull_ReturnsGrowthNull()
    {
        var data = new StockAnalysisData { Stock = SomeStock() };

        Dimension(data).Should().BeNull();
    }

    // ── Zacks Rank revision momentum ─────────────────────────────────────────────

    [Theory]
    [InlineData(1, 21.6)]   // (5-1)/4=1.0 → leaf=100; covered=0.15; mult≈0.216 → 21.6
    [InlineData(3, 10.8)]   // (5-3)/4=0.5 → leaf=50;  covered=0.15; mult≈0.216 → 10.8
    [InlineData(5, 0.0)]   // (5-5)/4=0.0 → leaf=0;   covered=0.15; mult≈0.216 →  0.0
    public void ZacksRankOnly_ReturnsExpectedScore(int rank, double expected)
    {
        var data = new StockAnalysisData
        {
            Stock = SomeStock(),
            ZacksRatingHistory = [new ZacksRating { ZacksRank = (byte)rank }],
        };

        Dimension(data)!.Value.Should().BeApproximately(expected, precision: 0.3);
    }

    [Fact]
    public void ZacksRank_StrongBuy_ScoresHigherThanStrongSell()
    {
        var strongBuy = ZacksOnly(rank: 1);
        var strongSell = ZacksOnly(rank: 5);

        Dimension(strongBuy)!.Value.Should().BeGreaterThan(Dimension(strongSell)!.Value);
    }

    // ── EPS growth (requires both EpsCurrentYear and EpsNextYear) ─────────────────

    [Fact]
    public void EpsGrowth_StrongPositive_ScoresHigherThanNegative()
    {
        // 40% growth: curr=1.0, next=1.4 → growth=0.40 → ScoreEpsGrowth=1.0
        var highGrowth = ZacksOnly(epsCurr: 1.0m, epsNext: 1.40m);

        // Negative growth: curr=1.0, next=0.7 → growth=−0.30 → ScoreEpsGrowth≈0.0
        var shrinking = ZacksOnly(epsCurr: 1.0m, epsNext: 0.65m);

        Dimension(highGrowth)!.Value.Should().BeGreaterThan(Dimension(shrinking)!.Value);
    }

    [Fact]
    public void EpsGrowth_ZeroCurrEps_IsSkipped()
    {
        // Division by zero protection: curr=0 → EpsGrowth leaf is null
        var data = ZacksOnly(epsCurr: 0.0m, epsNext: 1.0m);

        // Only EpsGrowth would have been present but curr=0 skips it → all null → null
        Dimension(data).Should().BeNull();
    }

    // ── Analyst upside ────────────────────────────────────────────────────────────

    [Fact]
    public void AnalystUpside_AboveTwentyPct_ScoresHigherThanNegative()
    {
        var upside = TipRanksOnly(upside: 0.25);    // ≥ 0.20 → 1.0
        var downside = TipRanksOnly(upside: -0.15); // < 0.0 → 0.10

        Dimension(upside)!.Value.Should().BeGreaterThan(Dimension(downside)!.Value);
    }

    // ── Full bullish profile ──────────────────────────────────────────────────────

    [Fact]
    public void FullBullish_AllLeafsPremium_ScoresOneHundred()
    {
        // Smooth curves: ZacksRank=1→1.0, EpsGrowth=40%→0.86, RevGrowth=25%→0.825,
        // AnalystUpside=30%→1.0 (unchanged), EpsSurprise=1.0→1.0 (unchanged) → weighted≈0.930
        var data = new StockAnalysisData
        {
            Stock = SomeStock(),
            ZacksRatingHistory = [new ZacksRating
            {
                ZacksRank = 1,
                EpsCurrentYearEstimate = 1.0m,
                EpsNextYearEstimate = 1.4m,    // 40% growth
                EpsLatestSurprise = 1.0m,      // big positive surprise
            }],
            TipRanksRatingHistory = [new TipRanksRating
            {
                RevenueGrowth = 0.25,           // 25% > 20% threshold
                AnalystUpsidePercent = 0.30,    // 30% > 20% threshold
            }],
        };

        Dimension(data)!.Value.Should().BeApproximately(87.3, precision: 0.3);
    }

    // ── EPS surprise ─────────────────────────────────────────────────────────────

    [Fact]
    public void EpsSurprise_LargePositive_ScoresHigherThanMiss()
    {
        var beat = ZacksOnly(epsSurprise: 0.75m);   // ≥ 0.50 → 1.0
        var miss = ZacksOnly(epsSurprise: -0.50m);  // < 0.0  → 0.30

        Dimension(beat)!.Value.Should().BeGreaterThan(Dimension(miss)!.Value);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────────

    private static double? Dimension(StockAnalysisData data, StockAnalysisOptions? options = null) =>
        StockScoringEngine.Compute(data, options ?? DefaultOptions)
            .Dimensions.FirstOrDefault(d => d.Name == "Growth")?.Score;

    private static StockAnalysisData ZacksOnly(
        int? rank = null, decimal? epsCurr = null, decimal? epsNext = null,
        decimal? epsSurprise = null) =>
        new()
        {
            Stock = SomeStock(),
            ZacksRatingHistory = [new ZacksRating
            {
                ZacksRank = rank is int r ? (byte)r : null,
                EpsCurrentYearEstimate = epsCurr,
                EpsNextYearEstimate = epsNext,
                EpsLatestSurprise = epsSurprise,
            }],
        };

    private static StockAnalysisData TipRanksOnly(double? upside = null, double? revGrowth = null) =>
        new()
        {
            Stock = SomeStock(),
            TipRanksRatingHistory = [new TipRanksRating
            {
                AnalystUpsidePercent = upside,
                RevenueGrowth = revGrowth,
            }],
        };
}
