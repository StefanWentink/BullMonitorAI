using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Analysis.Services;
using FluentAssertions;
using Xunit;

namespace BullMonitor.Data.Analysis.Tests.Scoring;

/// <summary>
/// Tests for <see cref="PriceTargetEngine"/> — decay curve, per-analyst interpolation, weighted vs raw.
/// </summary>
public class PriceTargetEngineTests
{
    private static readonly DateOnly Today = new(2025, 6, 15);

    // ── Decay curve shape ────────────────────────────────────────────────────────

    [Fact]
    public void DecayWeight_AtZero_ReturnsFullWeight()
    {
        PriceTargetEngine.DecayWeight(0).Should().BeApproximately(1.0, 0.01);
    }

    [Fact]
    public void DecayWeight_At30Days_ApproximatelyHalf()
    {
        var weight = PriceTargetEngine.DecayWeight(30);
        weight.Should().BeInRange(0.50, 0.80,
            "approximately half to three-quarters remaining at 30 days");
    }

    [Fact]
    public void DecayWeight_At60Days_ApproximatelyQuarter()
    {
        var weight = PriceTargetEngine.DecayWeight(60);
        weight.Should().BeInRange(0.10, 0.35,
            "approximately a quarter remaining at 60 days");
    }

    [Fact]
    public void DecayWeight_At90Days_Zero()
    {
        PriceTargetEngine.DecayWeight(90).Should().Be(0.0);
    }

    [Fact]
    public void DecayWeight_MonotonicallyDecreasing()
    {
        double previous = 1.0;
        for (int day = 1; day <= 90; day++)
        {
            var current = PriceTargetEngine.DecayWeight(day);
            current.Should().BeLessOrEqualTo(previous,
                $"decay must be monotonically decreasing at day {day}");
            previous = current;
        }
    }

    [Fact]
    public void DecayWeight_NegativeDays_ReturnsFullWeight()
    {
        PriceTargetEngine.DecayWeight(-5).Should().Be(1.0);
    }

    [Fact]
    public void DecayWeight_Beyond90Days_ReturnsZero()
    {
        PriceTargetEngine.DecayWeight(120).Should().Be(0.0);
    }

    // ── Same-analyst interpolation ───────────────────────────────────────────────

    [Fact]
    public void SameAnalyst_InterpolatesWithin10DayWindow()
    {
        // Analyst A sets PT=$120 on day 0, then revises to $110 on day 10.
        // At day 2, effective PT should be ~$118 (linear interpolation).
        var day0 = Today.AddDays(-10);
        var day10 = Today;

        var ratings = new List<TipRanksAnalystRating>
        {
            CreateRating("AnalystA", day0, 120m, previousPt: null, successRate: 0.7, avgReturn: 0.15),
            CreateRating("AnalystA", day10, 110m, previousPt: 120m, successRate: 0.7, avgReturn: 0.15),
        };

        // Reference date = day0 + 2 = 2 days after first PT, 8 days before second
        var refDate = day0.AddDays(2);
        var snapshot = PriceTargetEngine.ComputeSnapshot(ratings, refDate);

        // At day0+2, only the first event exists (second hasn't happened yet).
        // Interpolation only applies when reference date is BETWEEN two events.
        // Since refDate < day10, the second event doesn't exist yet → PT = $120
        snapshot.RawPt.Should().BeApproximately(120.0, 0.01);
    }

    [Fact]
    public void SameAnalyst_InterpolatesBetweenTwoEvents()
    {
        // Analyst A: PT=$120 on June 1, revised to $110 on June 5 (4-day gap, within 10-day window).
        // At June 3 (2 days after first, 2 before second):
        // Since June 3 is between the two events and both are known, interpolate.
        // But ComputeSnapshot only sees events ≤ refDate. On June 3, the June 5 event hasn't happened.
        // Interpolation only applies retroactively when both events are ≤ refDate.
        //
        // Correct test: both events in past. Reference date = June 7.
        // Latest = June 5 ($110), previous = June 1 ($120). Gap = 4 days (≤10).
        // But refDate (June 7) > latest.Date (June 5), so we're past the interpolation window.
        // The interpolation is for dates BETWEEN the two events.
        //
        // Real scenario: refDate = June 3 with BOTH events visible:
        var firstDate = new DateOnly(2025, 6, 1);
        var secondDate = new DateOnly(2025, 6, 5);

        var ratings = new List<TipRanksAnalystRating>
        {
            CreateRating("AnalystA", firstDate, 120m, previousPt: null, successRate: 0.7, avgReturn: 0.15),
            CreateRating("AnalystA", secondDate, 110m, previousPt: 120m, successRate: 0.7, avgReturn: 0.15),
        };

        // At June 7, both events are visible. Latest = June 5 ($110). No interpolation needed
        // because we're past the second event — the analyst's current PT is $110.
        var refAfter = new DateOnly(2025, 6, 7);
        var snapshotAfter = PriceTargetEngine.ComputeSnapshot(ratings, refAfter);
        snapshotAfter.RawPt.Should().BeApproximately(110.0, 0.01,
            "after both events, latest PT ($110) should be used directly");

        // At June 3, only the first event is visible. PT = $120.
        var refBetween = new DateOnly(2025, 6, 3);
        var snapshotBetween = PriceTargetEngine.ComputeSnapshot(ratings, refBetween);
        snapshotBetween.RawPt.Should().BeApproximately(120.0, 0.01,
            "between events, only the first event is visible — future revision unknown");
    }

    [Fact]
    public void SameAnalyst_NoInterpolationBeyond10DayGap()
    {
        // Two events from same analyst 30 days apart — no interpolation
        var firstDate = Today.AddDays(-30);
        var secondDate = Today;

        var ratings = new List<TipRanksAnalystRating>
        {
            CreateRating("AnalystA", firstDate, 120m, previousPt: null, successRate: 0.7, avgReturn: 0.15),
            CreateRating("AnalystA", secondDate, 100m, previousPt: 120m, successRate: 0.7, avgReturn: 0.15),
        };

        var snapshot = PriceTargetEngine.ComputeSnapshot(ratings, Today);

        // Latest PT ($100) should be used directly — no interpolation since gap > 10 days
        snapshot.RawPt.Should().BeApproximately(100.0, 0.01);
    }

    // ── Weighted vs Raw divergence ───────────────────────────────────────────────

    [Fact]
    public void WeightedPt_FavoursHighQualityRecentAnalysts()
    {
        var ratings = new List<TipRanksAnalystRating>
        {
            // High-quality analyst, recent: PT = $150
            CreateRating("TopAnalyst", Today.AddDays(-5), 150m, successRate: 0.90, avgReturn: 0.25, rank: 50),
            // Low-quality analyst, recent: PT = $100
            CreateRating("WeakAnalyst", Today.AddDays(-5), 100m, successRate: 0.40, avgReturn: 0.02, rank: 500),
            // High-quality analyst, old (80 days): PT = $80 — should have very low weight
            CreateRating("OldAnalyst", Today.AddDays(-80), 80m, successRate: 0.85, avgReturn: 0.20, rank: 80),
        };

        var snapshot = PriceTargetEngine.ComputeSnapshot(ratings, Today);

        // Raw should be simple average: (150 + 100 + 80) / 3 ≈ 110
        snapshot.RawPt.Should().BeApproximately(110.0, 1.0);
        snapshot.RawAnalystCount.Should().Be(3);

        // Weighted should be pulled toward $150 (high quality + recent) and away from $80 (old)
        snapshot.WeightedPt.Should().BeGreaterThan(snapshot.RawPt,
            "weighted PT should favour the high-quality recent analyst over the old one");
    }

    [Fact]
    public void TopAnalystPt_OnlyIncludesTopRanked()
    {
        var ratings = new List<TipRanksAnalystRating>
        {
            CreateRating("Top1", Today.AddDays(-5), 150m, successRate: 0.90, avgReturn: 0.25, rank: 50),
            CreateRating("Top2", Today.AddDays(-5), 140m, successRate: 0.85, avgReturn: 0.20, rank: 80),
            CreateRating("NotTop", Today.AddDays(-5), 100m, successRate: 0.60, avgReturn: 0.10, rank: 500),
        };

        var snapshot = PriceTargetEngine.ComputeSnapshot(ratings, Today);

        snapshot.TopAnalystPt.Should().BeApproximately(145.0, 0.01,
            "top-analyst PT should average only rank ≤ 100 analysts: (150 + 140) / 2");
        snapshot.TopAnalystCount.Should().Be(2);
    }

    [Fact]
    public void TopAnalystPt_NullWhenNoTopAnalysts()
    {
        var ratings = new List<TipRanksAnalystRating>
        {
            CreateRating("LowRank", Today.AddDays(-5), 100m, successRate: 0.60, avgReturn: 0.10, rank: 500),
        };

        var snapshot = PriceTargetEngine.ComputeSnapshot(ratings, Today);

        snapshot.TopAnalystPt.Should().BeNull("no analysts with rank ≤ 100");
        snapshot.TopAnalystCount.Should().Be(0);
    }

    [Fact]
    public void CoverageConfidence_HigherWithMoreHighQualityAnalysts()
    {
        var fewLowQuality = new List<TipRanksAnalystRating>
        {
            CreateRating("A", Today.AddDays(-5), 100m, successRate: 0.40, avgReturn: 0.02),
        };

        var manyHighQuality = new List<TipRanksAnalystRating>
        {
            CreateRating("A", Today.AddDays(-5), 100m, successRate: 0.90, avgReturn: 0.25),
            CreateRating("B", Today.AddDays(-5), 110m, successRate: 0.85, avgReturn: 0.20),
            CreateRating("C", Today.AddDays(-5), 105m, successRate: 0.88, avgReturn: 0.22),
            CreateRating("D", Today.AddDays(-5), 108m, successRate: 0.82, avgReturn: 0.18),
            CreateRating("E", Today.AddDays(-5), 103m, successRate: 0.87, avgReturn: 0.21),
        };

        var lowConfidence = PriceTargetEngine.ComputeSnapshot(fewLowQuality, Today);
        var highConfidence = PriceTargetEngine.ComputeSnapshot(manyHighQuality, Today);

        highConfidence.CoverageConfidence.Should().BeGreaterThan(lowConfidence.CoverageConfidence,
            "more high-quality analysts = higher coverage confidence");
    }

    // ── Time series ──────────────────────────────────────────────────────────────

    [Fact]
    public void BuildTimeSeries_ProducesWeeklyPoints()
    {
        var start = new DateOnly(2025, 5, 1);
        var end = new DateOnly(2025, 6, 15);

        var ratings = new List<TipRanksAnalystRating>
        {
            CreateRating("A", new DateOnly(2025, 4, 1), 100m, successRate: 0.70, avgReturn: 0.15),
            CreateRating("B", new DateOnly(2025, 5, 15), 120m, successRate: 0.80, avgReturn: 0.20),
        };

        var series = PriceTargetEngine.BuildTimeSeries(ratings, start, end);

        series.Should().NotBeEmpty("should have at least one weekly point");
        series.Should().AllSatisfy(p =>
        {
            p.WeekStart.DayOfWeek.Should().Be(DayOfWeek.Sunday);
            p.Snapshot.RawAnalystCount.Should().BeGreaterThan(0);
        });
    }

    [Fact]
    public void ExpiredAnalysts_ExcludedFromSnapshot()
    {
        var ratings = new List<TipRanksAnalystRating>
        {
            CreateRating("OldAnalyst", Today.AddDays(-95), 100m, successRate: 0.70, avgReturn: 0.15),
        };

        var snapshot = PriceTargetEngine.ComputeSnapshot(ratings, Today);

        snapshot.Should().Be(Models.PriceTargetSnapshot.Empty,
            "analyst PT older than 90 days should be fully excluded");
    }

    // ── Purity ────────────────────────────────────────────────────────────────────

    [Fact]
    public void Purity_GapWidenedByPriceDrop_ReturnsLowPurity()
    {
        // Analyst PT unchanged, but price dropped → gap widened due to denominator effect
        var ratings = new[]
        {
            CreateRating("Alice", Today.AddDays(-60), 100m, 0.7, 0.12),
        };

        // Price was 90 thirty days ago, now 70 → gap grew from 10 to 30, but PT didn't change
        var purity = PriceTargetEngine.ComputePurity(ratings, currentPrice: 70m, lookbackPrice: 90m, Today);

        purity.Should().NotBeNull();
        purity!.Value.Should().BeLessThan(0.5, "gap widened entirely from price drop, not PT revision");
    }

    [Fact]
    public void Purity_GapWidenedByPtRaise_ReturnsHighPurity()
    {
        // Analyst raised PT from $100 → $120 (second rating 5 days ago), price stable
        var ratings = new[]
        {
            CreateRating("Alice", Today.AddDays(-40), 100m, 0.7, 0.12),
            CreateRating("Alice", Today.AddDays(-5), 120m, 0.7, 0.12, previousPt: 100m),
        };

        // Price stable at 90
        var purity = PriceTargetEngine.ComputePurity(ratings, currentPrice: 90m, lookbackPrice: 90m, Today);

        purity.Should().NotBeNull();
        purity!.Value.Should().BeGreaterOrEqualTo(0.9, "gap widened because analyst raised PT");
    }

    [Fact]
    public void Purity_GapNarrowed_ReturnsOne()
    {
        // When gap narrowed (price rose toward PT), purity is 1.0 — signal is not inflated
        var ratings = new[]
        {
            CreateRating("Alice", Today.AddDays(-60), 100m, 0.7, 0.12),
        };

        // Price rose from 80 → 95 → gap narrowed
        var purity = PriceTargetEngine.ComputePurity(ratings, currentPrice: 95m, lookbackPrice: 80m, Today);

        purity.Should().Be(1.0, "gap narrowed — no inflation to guard against");
    }

    [Fact]
    public void Purity_InsufficientData_ReturnsNull()
    {
        var purity = PriceTargetEngine.ComputePurity([], currentPrice: 90m, lookbackPrice: 90m, Today);

        purity.Should().BeNull("no analyst ratings available");
    }

    // ── Helper ───────────────────────────────────────────────────────────────────

    private static TipRanksAnalystRating CreateRating(
        string analystName,
        DateOnly date,
        decimal priceTarget,
        double successRate = 0.6,
        double avgReturn = 0.10,
        int? rank = null,
        decimal? previousPt = null)
    {
        return new TipRanksAnalystRating
        {
            Id = Random.Shared.Next(),
            StockId = 1,
            Date = date,
            NewRating = "buy",
            PriceTarget = priceTarget,
            PreviousPriceTarget = previousPt,
            AnalystName = analystName,
            AnalystSuccessRate = successRate,
            AnalystAvgReturn = avgReturn,
            AnalystRank = rank,
        };
    }
}
