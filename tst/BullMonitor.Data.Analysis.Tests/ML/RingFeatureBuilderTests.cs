using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Models;
using BullMonitor.ML.Data;
using BullMonitor.ML.Features;
using FluentAssertions;
using Xunit;

namespace BullMonitor.Data.Analysis.Tests.ML;

/// <summary>
/// Unit tests for <see cref="RingFeatureBuilder"/>.
/// All tests are pure — no I/O, no DI.
/// </summary>
public sealed class RingFeatureBuilderTests
{
    // ── Helpers ──────────────────────────────────────────────────────────────

    private static StockAnalysisData EmptyData() =>
        new() { Stock = new Stock { Id = 1, Symbol = "TEST", Name = "Test Corp" } };

    private static RingScoreResult EmptyRing() => new()
    {
        RingDimensions = [],
        OverallRingScore = null,
        ForwardMomentumScore = null,
        ConvictionScore = null,
        ActiveForwardSignals = 0,
    };

    private static RingScoreResult FullRing(double score = 75.0) => new()
    {
        RingDimensions =
        [
            new("Momentum",          "Momentum",          "", 0, score, 2.0, []),
            new("AnalystConviction", "Conviction",         "", 1, score, 2.0, []),
            new("Growth",            "Growth",             "", 2, score, 2.0, []),
            new("Quality",           "Quality",            "", 3, score, 2.0, []),
            new("SmartMoney",        "Smart Money",        "", 4, score, 1.25, []),
            new("EstimateEngine",    "Estimate Engine",    "", 5, score, 1.25, []),
            new("CompoundingQuality","Compounding Quality","", 6, score, 1.25, []),
            new("ValueCatalyst",     "Value Catalyst",     "", 7, score, 1.25, []),
        ],
        OverallRingScore     = new("OverallRingScore", "Overall", "", 8, score, 0, []),
        ForwardMomentumScore = new("ForwardMomentum",  "Forward", "", 9, score, 0, []),
        ConvictionScore      = score,
        ActiveForwardSignals = 7,
    };

    // ── Null / empty ring → MlMissing ─────────────────────────────────────────

    [Fact]
    public void Build_EmptyRing_AllRingScoresAreMissing()
    {
        var vec = RingFeatureBuilder.Build(EmptyData(), EmptyRing());

        vec.OverallRingScore.Should().Be(MlMissing.Value);
        vec.MomentumPillar.Should().Be(MlMissing.Value);
        vec.ConvictionPillar.Should().Be(MlMissing.Value);
        vec.GrowthPillar.Should().Be(MlMissing.Value);
        vec.QualityPillar.Should().Be(MlMissing.Value);
        vec.SmartMoneyBridge.Should().Be(MlMissing.Value);
        vec.ForwardMomentumScore.Should().Be(MlMissing.Value);
        vec.ConvictionScore.Should().Be(MlMissing.Value);
    }

    [Fact]
    public void Build_EmptyData_FinvizAndEdgarFieldsAreMissing()
    {
        var vec = RingFeatureBuilder.Build(EmptyData(), FullRing());

        vec.Rsi14.Should().Be(MlMissing.Value);
        vec.ShortFloat.Should().Be(MlMissing.Value);
        vec.InstitutionalOwnership.Should().Be(MlMissing.Value);
        vec.FcfMargin.Should().Be(MlMissing.Value);
        vec.RoeTtm.Should().Be(MlMissing.Value);
    }

    [Fact]
    public void Build_EmptyData_ScoreVelocityAndRsAreMissing()
    {
        var vec = RingFeatureBuilder.Build(EmptyData(), FullRing());

        vec.ScoreTrend.Should().Be(MlMissing.Value);
        vec.RsRating.Should().Be(MlMissing.Value);
    }

    // ── Ring scores scale 0–100 → 0–1 ────────────────────────────────────────

    [Fact]
    public void Build_FullRing100_AllRingScoresAreOne()
    {
        var vec = RingFeatureBuilder.Build(EmptyData(), FullRing(score: 100.0));

        vec.OverallRingScore.Should().BeApproximately(1.0f, 0.001f);
        vec.MomentumPillar.Should().BeApproximately(1.0f, 0.001f);
        vec.ConvictionScore.Should().BeApproximately(1.0f, 0.001f);
        vec.ForwardMomentumScore.Should().BeApproximately(1.0f, 0.001f);
    }

    [Fact]
    public void Build_FullRing0_AllRingScoresAreZero()
    {
        var vec = RingFeatureBuilder.Build(EmptyData(), FullRing(score: 0.0));

        vec.OverallRingScore.Should().BeApproximately(0.0f, 0.001f);
        vec.MomentumPillar.Should().BeApproximately(0.0f, 0.001f);
    }

    [Fact]
    public void Build_FullRing75_ScoresApproximately075()
    {
        var vec = RingFeatureBuilder.Build(EmptyData(), FullRing(score: 75.0));

        vec.OverallRingScore.Should().BeApproximately(0.75f, 0.001f);
        vec.MomentumPillar.Should().BeApproximately(0.75f, 0.001f);
        vec.ForwardMomentumScore.Should().BeApproximately(0.75f, 0.001f);
    }

    // ── ActiveForwardSignals fraction ─────────────────────────────────────────

    [Fact]
    public void Build_SevenActiveSignals_FractionIsOne()
    {
        var vec = RingFeatureBuilder.Build(EmptyData(), FullRing());
        vec.ActiveForwardSignalsFraction.Should().BeApproximately(1.0f, 0.001f);
    }

    [Fact]
    public void Build_ZeroActiveSignals_FractionIsZero()
    {
        var ring = FullRing() with { ActiveForwardSignals = 0 };
        var vec = RingFeatureBuilder.Build(EmptyData(), ring);
        vec.ActiveForwardSignalsFraction.Should().BeApproximately(0.0f, 0.001f);
    }

    // ── ScoreTrend scaling ────────────────────────────────────────────────────

    [Fact]
    public void Build_PositiveTrend_ScoreTrendAboveHalf()
    {
        var data = EmptyData() with { ScoreVelocity = new ScoreVelocity { ScoreTrend = 2.0, Momentum = "Rising" } };
        var vec = RingFeatureBuilder.Build(data, FullRing());
        vec.ScoreTrend.Should().BeGreaterThan(0.5f);
    }

    [Fact]
    public void Build_NegativeTrend_ScoreTrendBelowHalf()
    {
        var data = EmptyData() with { ScoreVelocity = new ScoreVelocity { ScoreTrend = -2.0, Momentum = "Falling" } };
        var vec = RingFeatureBuilder.Build(data, FullRing());
        vec.ScoreTrend.Should().BeLessThan(0.5f);
    }

    [Fact]
    public void Build_ZeroTrend_ScoreTrendIsHalf()
    {
        var data = EmptyData() with { ScoreVelocity = new ScoreVelocity { ScoreTrend = 0.0, Momentum = "Stable" } };
        var vec = RingFeatureBuilder.Build(data, FullRing());
        vec.ScoreTrend.Should().BeApproximately(0.5f, 0.001f);
    }

    // ── Finviz features ───────────────────────────────────────────────────────

    [Fact]
    public void Build_FinvizPresent_RsiAndShortFloatPopulated()
    {
        var finviz = new FinvizSnapshot { Id = 1, StockId = 1, Date = DateOnly.MinValue, Rsi14 = 60.0, ShortFloat = 0.05, InstitutionalOwnership = 0.70 };
        var data = EmptyData() with { FinvizHistory = [finviz] };
        var vec = RingFeatureBuilder.Build(data, FullRing());

        vec.Rsi14.Should().BeApproximately(0.60f, 0.001f);
        vec.ShortFloat.Should().BeApproximately(0.10f, 0.001f);        // 0.05 / 0.50 range → 0.10
        vec.InstitutionalOwnership.Should().BeApproximately(0.70f, 0.001f);
    }

    // ── Ring coverage ─────────────────────────────────────────────────────────

    [Fact]
    public void Build_AllPillarsScored_CoverageIsOne()
    {
        var vec = RingFeatureBuilder.Build(EmptyData(), FullRing());
        vec.RingCoverage.Should().BeApproximately(1.0f, 0.001f);
    }

    [Fact]
    public void Build_NoPillars_CoverageIsMissing()
    {
        var vec = RingFeatureBuilder.Build(EmptyData(), EmptyRing());
        vec.RingCoverage.Should().Be(MlMissing.Value);
    }

    [Fact]
    public void Build_HalfPillarsNull_CoverageIsHalf()
    {
        var ring = new RingScoreResult
        {
            RingDimensions =
            [
                new("Momentum", "Momentum", "", 0, 70.0, 2.0, []),
                new("AnalystConviction", "Conviction", "", 1, null, 2.0, []),
                new("Growth", "Growth", "", 2, 70.0, 2.0, []),
                new("Quality", "Quality", "", 3, null, 2.0, []),
            ],
            OverallRingScore     = null,
            ForwardMomentumScore = null,
            ConvictionScore      = null,
            ActiveForwardSignals = 0,
        };
        var vec = RingFeatureBuilder.Build(EmptyData(), ring);
        vec.RingCoverage.Should().BeApproximately(0.5f, 0.001f);
    }
}
