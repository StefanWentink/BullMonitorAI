using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Analysis.Services;
using FluentAssertions;
using Xunit;

namespace BullMonitor.Data.Analysis.Tests.Scoring;

/// <summary>
/// Unit tests for <see cref="ScoreVelocityCalculator"/> — OLS slope computation,
/// delta fields, and momentum classification.
/// </summary>
public sealed class ScoreVelocityTests
{
    private static DateOnly Day(int offset) =>
        DateOnly.FromDateTime(new DateTime(2025, 1, 1)).AddDays(offset);

    private static StockScoreHistory Snap(int stockId, int dayOffset, double score, int? rank = null) =>
        new()
        {
            StockId      = stockId,
            SnapshotDate = Day(dayOffset),
            OverallScore = score,
            Rank         = rank,
        };

    // ── Compute(batch) ────────────────────────────────────────────────────────────

    [Fact]
    public void Compute_InsufficientData_ProducesNoEntry()
    {
        var window = new List<StockScoreHistory>
        {
            Snap(1, 0, 60.0),
            Snap(1, 1, 61.0),
            Snap(1, 2, 62.0), // only 3 rows — below MinDataPoints=5
        };

        var result = ScoreVelocityCalculator.Compute(window);
        result.Should().NotContainKey(1);
    }

    [Fact]
    public void Compute_FivePoints_ProducesEntry()
    {
        var window = Enumerable.Range(0, 5)
            .Select(i => Snap(42, i, 50.0 + i))
            .ToList();

        var result = ScoreVelocityCalculator.Compute(window);
        result.Should().ContainKey(42);
    }

    [Fact]
    public void Compute_MultipleStocks_ProducesOneEntryPerStock()
    {
        var window = Enumerable.Range(0, 6).Select(i => Snap(1, i, 50.0 + i))
            .Concat(Enumerable.Range(0, 6).Select(i => Snap(2, i, 70.0 - i)))
            .ToList();

        var result = ScoreVelocityCalculator.Compute(window);
        result.Should().ContainKeys(1, 2);
    }

    // ── OLS slope ─────────────────────────────────────────────────────────────────

    [Fact]
    public void ComputeOne_PerfectlyRising_PositiveSlope()
    {
        // Scores rise by exactly 1 point per day for 10 days → slope ≈ 1.0 / day
        var rows = Enumerable.Range(0, 10)
            .Select(i => Snap(1, i, 50.0 + i))
            .ToList();

        var vel = ScoreVelocityCalculator.ComputeOne(rows);
        vel.ScoreTrend.Should().BeApproximately(1.0, 0.01);
    }

    [Fact]
    public void ComputeOne_PerfectlyFalling_NegativeSlope()
    {
        var rows = Enumerable.Range(0, 10)
            .Select(i => Snap(1, i, 80.0 - i * 2))
            .ToList();

        var vel = ScoreVelocityCalculator.ComputeOne(rows);
        vel.ScoreTrend.Should().BeApproximately(-2.0, 0.01);
    }

    [Fact]
    public void ComputeOne_FlatScores_SlopeNearZero()
    {
        var rows = Enumerable.Range(0, 10)
            .Select(i => Snap(1, i, 65.0))
            .ToList();

        var vel = ScoreVelocityCalculator.ComputeOne(rows);
        vel.ScoreTrend.Should().BeApproximately(0.0, 0.001);
    }

    // ── ScoreDelta30D ─────────────────────────────────────────────────────────────

    [Fact]
    public void ComputeOne_ScoreDelta30D_IsLastMinusFirst()
    {
        var rows = Enumerable.Range(0, 8)
            .Select(i => Snap(1, i * 4, 50.0 + i))
            .ToList();

        var vel = ScoreVelocityCalculator.ComputeOne(rows);
        vel.ScoreDelta30D.Should().BeApproximately(7.0, 0.01);
    }

    // ── RankDelta20D ──────────────────────────────────────────────────────────────

    [Fact]
    public void ComputeOne_RankDelta_ImprovedRank_IsNegative()
    {
        var rows = new List<StockScoreHistory>
        {
            Snap(1, 0, 60, rank: 100),
            Snap(1, 1, 61, rank: 90),
            Snap(1, 2, 62, rank: 85),
            Snap(1, 3, 63, rank: 80),
            Snap(1, 4, 64, rank: 70),
            Snap(1, 5, 65, rank: 50), // rank improved (lower = better)
        };

        var vel = ScoreVelocityCalculator.ComputeOne(rows);
        vel.RankDelta20D.Should().BeLessThan(0, "improving rank means negative delta");
    }

    // ── Momentum classification ───────────────────────────────────────────────────

    [Fact]
    public void Momentum_StrongRisingSlope_AndGoodRankDelta_IsRising()
    {
        var rows = Enumerable.Range(0, 20)
            .Select(i => Snap(1, i, 40.0 + i * 0.5, rank: 200 - i))
            .ToList();

        var vel = ScoreVelocityCalculator.ComputeOne(rows);
        vel.Momentum.Should().Be("Rising");
    }

    [Fact]
    public void Momentum_StrongFallingSlope_IsFalling()
    {
        var rows = Enumerable.Range(0, 10)
            .Select(i => Snap(1, i, 80.0 - i * 1.0))
            .ToList();

        var vel = ScoreVelocityCalculator.ComputeOne(rows);
        vel.Momentum.Should().Be("Falling");
    }

    [Fact]
    public void Momentum_FlatSlope_IsStable()
    {
        var rows = Enumerable.Range(0, 10)
            .Select(i => Snap(1, i, 60.0 + (i % 2 == 0 ? 0.05 : -0.05)))
            .ToList();

        var vel = ScoreVelocityCalculator.ComputeOne(rows);
        vel.Momentum.Should().Be("Stable");
    }
}
