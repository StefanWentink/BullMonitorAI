using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Configuration;
using BullMonitor.Data.Analysis.Services;
using FluentAssertions;
using Xunit;

namespace BullMonitor.Data.Analysis.Tests.Scoring;

/// <summary>
/// Tests for all 4 Factor Ring bridges: Smart Money, Estimate Engine,
/// Compounding Quality, Value Catalyst.
/// </summary>
public sealed class RingBridgeTests
{
    private static readonly StockAnalysisOptions Opts = new();
    private static Stock AStock() => new() { Symbol = "TST", Name = "Test Corp" };

    // ── SMART MONEY BRIDGE ────────────────────────────────────────────────────────

    [Fact]
    public void SmartMoneyBridge_PositiveFlowHighSmartScore_HighScore()
    {
        var data = new StockAnalysisData
        {
            Stock = AStock(),
            TipRanksRatingHistory =
            [
                new TipRanksRating
                {
                    Date                 = DateOnly.FromDateTime(DateTime.Today),
                    SmartScore           = 9,
                    InvestorChange7Days  = 0.03,
                    InvestorChange30Days = 0.02,
                },
            ],
            ConsensusHistory = BuildConsensusHistory(oldBuyRatio: 0.55, newBuyRatio: 0.75),
        };

        var result = FactorRingEngine.Compute(data, Opts);
        var bridge = result.RingDimensions.FirstOrDefault(d => d.Name == "SmartMoneyBridge");

        bridge.Should().NotBeNull();
        bridge!.Score.Should().BeGreaterThan(60);
    }

    [Fact]
    public void SmartMoneyBridge_NegativeFlowLowSmartScore_LowScore()
    {
        var data = new StockAnalysisData
        {
            Stock = AStock(),
            TipRanksRatingHistory =
            [
                new TipRanksRating
                {
                    Date                 = DateOnly.FromDateTime(DateTime.Today),
                    SmartScore           = 2,
                    InvestorChange7Days  = -0.04,
                    InvestorChange30Days = -0.03,
                },
            ],
            ConsensusHistory = BuildConsensusHistory(oldBuyRatio: 0.75, newBuyRatio: 0.45),
        };

        var result = FactorRingEngine.Compute(data, Opts);
        var bridge = result.RingDimensions.FirstOrDefault(d => d.Name == "SmartMoneyBridge");

        bridge.Should().NotBeNull();
        bridge!.Score.Should().BeLessThan(40);
    }

    // ── ESTIMATE ENGINE BRIDGE ────────────────────────────────────────────────────

    [Fact]
    public void EstimateEngineBridge_ZacksRank1WithRaises_HighScore()
    {
        var data = new StockAnalysisData
        {
            Stock = AStock(),
            ZacksRatingHistory =
            [
                new ZacksRating { Date = DateOnly.FromDateTime(DateTime.Today), ZacksRank = 1 },
            ],
            TipRanksRatingHistory =
            [
                new TipRanksRating
                {
                    Date                = DateOnly.FromDateTime(DateTime.Today),
                    AnalystPriceTarget  = 180m,
                    AnalystUpsidePercent = 0.20,
                },
            ],
            AnalystRatings = BuildPtRatings(count: 5, raisePct: 0.12),
        };

        var result = FactorRingEngine.Compute(data, Opts);
        var bridge = result.RingDimensions.FirstOrDefault(d => d.Name == "EstimateEngineBridge");

        bridge.Should().NotBeNull();
        bridge!.Score.Should().BeGreaterThan(55);
    }

    [Fact]
    public void EstimateEngineBridge_ZacksRank5NegativeUpside_LowScore()
    {
        var data = new StockAnalysisData
        {
            Stock = AStock(),
            ZacksRatingHistory =
            [
                new ZacksRating { Date = DateOnly.FromDateTime(DateTime.Today), ZacksRank = 5 },
            ],
            TipRanksRatingHistory =
            [
                new TipRanksRating
                {
                    Date                 = DateOnly.FromDateTime(DateTime.Today),
                    AnalystUpsidePercent = -0.15,
                },
            ],
        };

        var result = FactorRingEngine.Compute(data, Opts);
        var bridge = result.RingDimensions.FirstOrDefault(d => d.Name == "EstimateEngineBridge");

        bridge.Should().NotBeNull();
        bridge!.Score.Should().BeLessThan(35);
    }

    // ── COMPOUNDING QUALITY BRIDGE ────────────────────────────────────────────────

    [Fact]
    public void CompoundingQualityBridge_GoodPegAndEarningsQuality_HighScore()
    {
        var data = new StockAnalysisData
        {
            Stock = AStock(),
            TipRanksRatingHistory =
            [
                new TipRanksRating { Date = DateOnly.FromDateTime(DateTime.Today), PegRatio = 1.0 },
            ],
            EdgarMetrics = new EdgarMetrics
            {
                OcfNiRatio       = 1.25,
                FcfMarginSlope8Q = 0.015,
                RdToRevenue      = 0.12,
            },
        };

        var result = FactorRingEngine.Compute(data, Opts);
        var bridge = result.RingDimensions.FirstOrDefault(d => d.Name == "CompoundingQualityBridge");

        bridge.Should().NotBeNull();
        bridge!.Score.Should().BeGreaterThan(60);
    }

    [Fact]
    public void CompoundingQualityBridge_AccrualsRisk_PenalisesEarningsQuality()
    {
        var data = new StockAnalysisData
        {
            Stock = AStock(),
            TipRanksRatingHistory =
            [
                new TipRanksRating { Date = DateOnly.FromDateTime(DateTime.Today), PegRatio = 3.5 },
            ],
            EdgarMetrics = new EdgarMetrics
            {
                OcfNiRatio       = 0.50,  // accruals risk — below 0.70 threshold
                FcfMarginSlope8Q = -0.03,
            },
        };

        var result = FactorRingEngine.Compute(data, Opts);
        var bridge = result.RingDimensions.FirstOrDefault(d => d.Name == "CompoundingQualityBridge");

        bridge.Should().NotBeNull();
        // EarningsQuality leaf should score 0 (OCF/NI < 0.70)
        var earningsQualLeaf = bridge!.SubScores.FirstOrDefault(l => l.Name == "EarningsQuality");
        earningsQualLeaf!.Score.Should().Be(0);
    }

    // ── VALUE CATALYST BRIDGE ─────────────────────────────────────────────────────

    [Fact]
    public void ValueCatalystBridge_NearHighGoodPiotroski_HighScore()
    {
        var data = new StockAnalysisData
        {
            Stock = AStock(),
            TipRanksRatingHistory =
            [
                new TipRanksRating
                {
                    Date             = DateOnly.FromDateTime(DateTime.Today),
                    FundamentalScore = 78,
                    EpsTtm           = 5.0,
                },
            ],
            LatestFinviz = new FinvizSnapshot
            {
                FiftyTwoWeekHighDistance = -0.02,
                PeRatio                  = 18m,
            },
            EdgarMetrics = new EdgarMetrics { PiotroskiScore = 8 },
        };

        var result = FactorRingEngine.Compute(data, Opts);
        var bridge = result.RingDimensions.FirstOrDefault(d => d.Name == "ValueCatalystBridge");

        bridge.Should().NotBeNull();
        bridge!.Score.Should().BeGreaterThan(65);
    }

    [Fact]
    public void ValueCatalystBridge_PiotroskiScoreLinear()
    {
        // Piotroski 9 should score 100, 0 should score 0
        var highData = ValueCatalystData(piotroski: 9);
        var lowData  = ValueCatalystData(piotroski: 0);

        var highLeaf = GetPiotroskiLeaf(highData);
        var lowLeaf  = GetPiotroskiLeaf(lowData);

        highLeaf.Should().BeApproximately(100, 1);
        lowLeaf.Should().BeApproximately(0, 1);
    }

    // ── Coverage ──────────────────────────────────────────────────────────────────

    [Fact]
    public void AllBridges_NullData_ReturnNullGracefully()
    {
        var data = new StockAnalysisData { Stock = AStock() };
        var result = FactorRingEngine.Compute(data, Opts);

        // With no data, most bridges should be null
        result.RingDimensions.Should().NotContain(d => d.Name == "SmartMoneyBridge");
        result.RingDimensions.Should().NotContain(d => d.Name == "CompoundingQualityBridge");
        result.RingDimensions.Should().NotContain(d => d.Name == "ValueCatalystBridge");
    }

    // ── Helpers ───────────────────────────────────────────────────────────────────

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
            new() { Date = DateOnly.FromDateTime(DateTime.Today).AddDays(-30), BuyCount = (int)(total * newBuyRatio), HoldCount = total - (int)(total * newBuyRatio), SellCount = 0 },
            new() { Date = DateOnly.FromDateTime(DateTime.Today).AddDays(-15), BuyCount = (int)(total * newBuyRatio), HoldCount = total - (int)(total * newBuyRatio), SellCount = 0 },
            new() { Date = DateOnly.FromDateTime(DateTime.Today).AddDays(-5),  BuyCount = (int)(total * newBuyRatio), HoldCount = total - (int)(total * newBuyRatio), SellCount = 0 },
        ];
    }

    private static IReadOnlyList<TipRanksAnalystRating> BuildPtRatings(int count, double raisePct) =>
        Enumerable.Range(0, count).Select(i => new TipRanksAnalystRating
        {
            Date                = DateOnly.FromDateTime(DateTime.Today).AddDays(-i * 3),
            NewRating           = "Buy",
            PriceTarget         = 180m,
            PreviousPriceTarget = (decimal)(180.0 / (1.0 + raisePct)),
            AnalystSuccessRate  = 0.70,
            AnalystAvgReturn    = 0.15,
        }).ToList();

    private static StockAnalysisData ValueCatalystData(int piotroski) =>
        new()
        {
            Stock        = AStock(),
            EdgarMetrics = new EdgarMetrics { PiotroskiScore = piotroski },
        };

    private static double? GetPiotroskiLeaf(StockAnalysisData data)
    {
        var result = FactorRingEngine.Compute(data, Opts);
        var bridge = result.RingDimensions.FirstOrDefault(d => d.Name == "ValueCatalystBridge");
        return bridge?.SubScores.FirstOrDefault(l => l.Name == "PiotroskiSignal")?.Score;
    }
}
