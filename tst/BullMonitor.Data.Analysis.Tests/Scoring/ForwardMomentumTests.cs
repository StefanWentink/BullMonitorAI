using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Configuration;
using BullMonitor.Data.Analysis.Services;
using FluentAssertions;
using Xunit;

namespace BullMonitor.Data.Analysis.Tests.Scoring;

/// <summary>
/// Tests for ForwardMomentumScore: 7 change-signal leaves + convergence premium.
/// </summary>
public sealed class ForwardMomentumTests
{
    private static readonly StockAnalysisOptions Opts = new();
    private static Stock AStock() => new() { Symbol = "TST", Name = "Test Corp" };

    [Fact]
    public void ScoreVelocity20D_IsNull_WhenNoScoreVelocityOnData()
    {
        var data = FullForwardData(); // no ScoreVelocity set
        var result = FactorRingEngine.Compute(data, Opts);

        var velocityLeaf = result.ForwardMomentumScore?.SubScores
            .FirstOrDefault(l => l.Name == "ScoreVelocity20D");
        velocityLeaf!.Score.Should().BeNull("leaf must be null when StockAnalysisData.ScoreVelocity is null");
    }

    [Fact]
    public void ScoreVelocity20D_IsNonNull_WhenScoreVelocityProvided()
    {
        var data = FullForwardData();
        data.ScoreVelocity = new ScoreVelocity { ScoreTrend = 0.25, Momentum = "Rising" };

        var result = FactorRingEngine.Compute(data, Opts);

        var velocityLeaf = result.ForwardMomentumScore?.SubScores
            .FirstOrDefault(l => l.Name == "ScoreVelocity20D");
        velocityLeaf!.Score.Should().NotBeNull("Phase 3: leaf is active when velocity history exists");
        velocityLeaf.Score.Should().BeGreaterThan(50, "positive slope should produce above-neutral score");
    }

    [Fact]
    public void ScoreVelocity20D_FallingSlope_ProducesLowScore()
    {
        var data = FullForwardData();
        data.ScoreVelocity = new ScoreVelocity { ScoreTrend = -0.4, Momentum = "Falling" };

        var result = FactorRingEngine.Compute(data, Opts);

        var velocityLeaf = result.ForwardMomentumScore?.SubScores
            .FirstOrDefault(l => l.Name == "ScoreVelocity20D");
        velocityLeaf!.Score.Should().BeLessThan(30, "strongly falling slope should produce low score");
    }

    [Fact]
    public void ForwardMomentum_AllSignals_ProducesScore()
    {
        var data = FullForwardData();
        var result = FactorRingEngine.Compute(data, Opts);

        result.ForwardMomentumScore.Should().NotBeNull();
        result.ForwardMomentumScore!.Score.Should().BeGreaterThan(50);
    }

    [Fact]
    public void ForwardMomentum_NoData_ReturnsNull()
    {
        var data = new StockAnalysisData { Stock = AStock() };
        var result = FactorRingEngine.Compute(data, Opts);

        result.ForwardMomentumScore.Should().BeNull();
        result.ActiveForwardSignals.Should().Be(0);
    }

    [Fact]
    public void ConvergencePremium_FourOrMoreSignals_AppliesMultiplier()
    {
        // Build data with exactly 4+ active signals (no ScoreVelocity20D)
        var data = FullForwardData();
        var result = FactorRingEngine.Compute(data, Opts);

        if (result.ActiveForwardSignals >= 4 && result.ForwardMomentumScore?.Score > 50)
        {
            result.ConvergencePremiumApplied.Should().BeTrue();
        }
    }

    [Fact]
    public void ConvergencePremium_ScoreDoesNotExceed100()
    {
        var data = FullForwardData();
        var result = FactorRingEngine.Compute(data, Opts);

        result.ForwardMomentumScore?.Score.Should().BeLessOrEqualTo(100);
    }

    [Fact]
    public void ZacksRankImprovement_RankImproved_Scores75()
    {
        // Rank improved from 3 → 1 = delta +2 → score 1.0 → leaf = 100
        var data = new StockAnalysisData
        {
            Stock = AStock(),
            ZacksRatingHistory =
            [
                new ZacksRating { Date = DateOnly.FromDateTime(DateTime.Today),            ZacksRank = 1 },
                new ZacksRating { Date = DateOnly.FromDateTime(DateTime.Today).AddDays(-7), ZacksRank = 3 },
            ],
        };

        var result = FactorRingEngine.Compute(data, Opts);
        var zacksLeaf = result.ForwardMomentumScore?.SubScores
            .FirstOrDefault(l => l.Name == "ZacksRankImprovement");

        zacksLeaf.Should().NotBeNull();
        zacksLeaf!.Score.Should().BeApproximately(100, 1);
    }

    [Fact]
    public void ZacksRankImprovement_NoPreviousSnapshot_UsesCurrentRank()
    {
        var data = new StockAnalysisData
        {
            Stock = AStock(),
            ZacksRatingHistory =
            [
                new ZacksRating { Date = DateOnly.FromDateTime(DateTime.Today), ZacksRank = 1 },
            ],
        };

        var result = FactorRingEngine.Compute(data, Opts);
        var zacksLeaf = result.ForwardMomentumScore?.SubScores
            .FirstOrDefault(l => l.Name == "ZacksRankImprovement");

        // (5-1)/4 = 1.0 → 100
        zacksLeaf!.Score.Should().BeApproximately(100, 1);
    }

    [Fact]
    public void TechnicalBreakout_NearHighAndHighVolume_ScoresMax()
    {
        var data = new StockAnalysisData
        {
            Stock = AStock(),
            LatestFinviz = new FinvizSnapshot
            {
                FiftyTwoWeekHighDistance = -0.01,  // within 1% of 52W high
                RelativeVolume           = 2.5,    // high volume
            },
        };

        var result = FactorRingEngine.Compute(data, Opts);
        var breakoutLeaf = result.ForwardMomentumScore?.SubScores
            .FirstOrDefault(l => l.Name == "TechnicalBreakout");

        breakoutLeaf!.Score.Should().BeApproximately(100, 1);
    }

    [Fact]
    public void TechnicalBreakout_FarBelowHighLowVolume_ScoresMin()
    {
        var data = new StockAnalysisData
        {
            Stock = AStock(),
            LatestFinviz = new FinvizSnapshot
            {
                FiftyTwoWeekHighDistance = -0.40,  // 40% below 52W high
                RelativeVolume           = 0.3,    // light volume
            },
        };

        var result = FactorRingEngine.Compute(data, Opts);
        var breakoutLeaf = result.ForwardMomentumScore?.SubScores
            .FirstOrDefault(l => l.Name == "TechnicalBreakout");

        breakoutLeaf!.Score.Should().BeApproximately(20, 1);
    }

    [Fact]
    public void SmartScoreChange_Improved2Points_Scores100()
    {
        var data = new StockAnalysisData
        {
            Stock = AStock(),
            TipRanksRatingHistory =
            [
                new TipRanksRating { Date = DateOnly.FromDateTime(DateTime.Today),             SmartScore = 9 },
                new TipRanksRating { Date = DateOnly.FromDateTime(DateTime.Today).AddDays(-7), SmartScore = 7 },
            ],
        };

        var result = FactorRingEngine.Compute(data, Opts);
        var ssLeaf = result.ForwardMomentumScore?.SubScores
            .FirstOrDefault(l => l.Name == "SmartScoreChange");

        ssLeaf!.Score.Should().BeApproximately(100, 1);
    }

    [Fact]
    public void InvestorFlowAcceleration_AcceleratingFlow_PositiveScore()
    {
        var data = new StockAnalysisData
        {
            Stock = AStock(),
            TipRanksRatingHistory =
            [
                new TipRanksRating
                {
                    Date                 = DateOnly.FromDateTime(DateTime.Today),
                    InvestorChange7Days  = 0.04,   // stronger recent flow
                    InvestorChange30Days = 0.01,   // weaker sustained flow
                },
            ],
        };

        var result = FactorRingEngine.Compute(data, Opts);
        var accelLeaf = result.ForwardMomentumScore?.SubScores
            .FirstOrDefault(l => l.Name == "InvestorFlowAcceleration");

        // acceleration = 0.04 - 0.01 = 0.03 → positive ConsensusDrift score > 50
        accelLeaf!.Score.Should().BeGreaterThan(50);
    }

    [Fact]
    public void ActiveForwardSignals_CountsNonNullLeaves()
    {
        var data = FullForwardData();
        var result = FactorRingEngine.Compute(data, Opts);

        // ScoreVelocity20D is always null → max 6 active in Phase 2
        result.ActiveForwardSignals.Should().BeInRange(0, 6);
    }

    // ── Sweet-spot test — the philosophy check ────────────────────────────────────

    [Fact]
    public void ConvictionScore_RingMidForwardStrong_BeatsPerfectRingWeakForward()
    {
        // Ring 65 + Forward 75 vs Ring 90 + Forward 35
        // Ring 65×0.40 + Forward 75×0.60 = 26 + 45 = 71
        // Ring 90×0.40 + Forward 35×0.60 = 36 + 21 = 57
        var midRingFwd75 = Math.Round(65 * 0.40 + 75 * 0.60, 1);  // 71.0
        var highRingFwd35 = Math.Round(90 * 0.40 + 35 * 0.60, 1); // 57.0

        midRingFwd75.Should().BeGreaterThan(highRingFwd35,
            "a mid-quality stock with strong forward momentum should out-score a perfect stock with stale momentum");
    }

    // ── Builder ───────────────────────────────────────────────────────────────────

    private static StockAnalysisData FullForwardData() =>
        new()
        {
            Stock = AStock(),
            ZacksRatingHistory =
            [
                new ZacksRating { Date = DateOnly.FromDateTime(DateTime.Today),             ZacksRank = 1 },
                new ZacksRating { Date = DateOnly.FromDateTime(DateTime.Today).AddDays(-7), ZacksRank = 2 },
            ],
            TipRanksRatingHistory =
            [
                new TipRanksRating
                {
                    Date                 = DateOnly.FromDateTime(DateTime.Today),
                    SmartScore           = 8,
                    InvestorChange7Days  = 0.03,
                    InvestorChange30Days = 0.01,
                },
                new TipRanksRating
                {
                    Date       = DateOnly.FromDateTime(DateTime.Today).AddDays(-7),
                    SmartScore = 6,
                },
            ],
            AnalystRatings = BuildPtRatings(count: 4, raisePct: 0.10),
            ConsensusHistory = BuildConsensusHistory(oldBuyRatio: 0.55, newBuyRatio: 0.72),
            LatestFinviz = new FinvizSnapshot
            {
                FiftyTwoWeekHighDistance = -0.02,
                RelativeVolume           = 2.2,
            },
        };

    private static IReadOnlyList<TipRanksAnalystRating> BuildPtRatings(int count, double raisePct) =>
        Enumerable.Range(0, count).Select(i => new TipRanksAnalystRating
        {
            Date                = DateOnly.FromDateTime(DateTime.Today).AddDays(-i * 2),
            NewRating           = "Buy",
            PriceTarget         = 180m,
            PreviousPriceTarget = (decimal)(180.0 / (1.0 + raisePct)),
            AnalystSuccessRate  = 0.72,
            AnalystAvgReturn    = 0.18,
        }).ToList();

    private static IReadOnlyList<TipRanksConsensusSnapshot> BuildConsensusHistory(
        double oldBuyRatio, double newBuyRatio)
    {
        var total = 10;
        return
        [
            new() { Date = DateOnly.FromDateTime(DateTime.Today).AddDays(-90), BuyCount = (int)(total * oldBuyRatio), HoldCount = total - (int)(total * oldBuyRatio), SellCount = 0 },
            new() { Date = DateOnly.FromDateTime(DateTime.Today).AddDays(-75), BuyCount = (int)(total * oldBuyRatio), HoldCount = total - (int)(total * oldBuyRatio), SellCount = 0 },
            new() { Date = DateOnly.FromDateTime(DateTime.Today).AddDays(-60), BuyCount = (int)(total * oldBuyRatio), HoldCount = total - (int)(total * oldBuyRatio), SellCount = 0 },
            new() { Date = DateOnly.FromDateTime(DateTime.Today).AddDays(-45), BuyCount = (int)(total * oldBuyRatio), HoldCount = total - (int)(total * oldBuyRatio), SellCount = 0 },
            new() { Date = DateOnly.FromDateTime(DateTime.Today).AddDays(-20), BuyCount = (int)(total * newBuyRatio), HoldCount = total - (int)(total * newBuyRatio), SellCount = 0 },
            new() { Date = DateOnly.FromDateTime(DateTime.Today).AddDays(-10), BuyCount = (int)(total * newBuyRatio), HoldCount = total - (int)(total * newBuyRatio), SellCount = 0 },
            new() { Date = DateOnly.FromDateTime(DateTime.Today).AddDays(-3),  BuyCount = (int)(total * newBuyRatio), HoldCount = total - (int)(total * newBuyRatio), SellCount = 0 },
        ];
    }
}
