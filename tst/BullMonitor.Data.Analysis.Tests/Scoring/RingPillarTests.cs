using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Configuration;
using BullMonitor.Data.Analysis.Services;
using FluentAssertions;
using Xunit;

namespace BullMonitor.Data.Analysis.Tests.Scoring;

/// <summary>
/// Tests for all 4 Factor Ring pillars: Momentum, Conviction, Growth, Quality.
/// Each pillar test verifies score directionality, null-safety and key curve behaviour.
/// </summary>
public sealed class RingPillarTests
{
    private static readonly StockAnalysisOptions Opts = new();

    private static Stock AStock() => new() { Symbol = "TST", Name = "Test Corp" };

    // ── MOMENTUM PILLAR ───────────────────────────────────────────────────────────

    [Fact]
    public void MomentumPillar_AllSignals_ProducesScore()
    {
        var data = MomentumData(rs: 85, rsi: 58, relVol: 2.0,
            sma20: 0.05, sma50: 0.08, sma200: 0.12,
            highDist: -0.02, month: 0.10, quarter: 0.18, halfYear: 0.25);

        var result = FactorRingEngine.Compute(data, Opts);
        var momentum = result.RingDimensions.FirstOrDefault(d => d.Name == "MomentumPillar");

        momentum.Should().NotBeNull();
        momentum!.Score.Should().BeGreaterThan(60);
    }

    [Fact]
    public void MomentumPillar_NullData_ReturnsNull()
    {
        var data = new StockAnalysisData { Stock = AStock() };

        var result = FactorRingEngine.Compute(data, Opts);
        var momentum = result.RingDimensions.FirstOrDefault(d => d.Name == "MomentumPillar");

        // No Finviz, no RS → no score
        momentum.Should().BeNull();
    }

    [Fact]
    public void MomentumPillar_WeakSignals_ScoresBelowStrong()
    {
        var strong = MomentumData(rs: 90, rsi: 55, relVol: 3.0,
            sma20: 0.08, sma50: 0.10, sma200: 0.15,
            highDist: -0.01, month: 0.15, quarter: 0.22, halfYear: 0.30);

        var weak = MomentumData(rs: 30, rsi: 80,  // overbought
            relVol: 0.3, sma20: -0.05, sma50: -0.08, sma200: -0.12,
            highDist: -0.40, month: -0.05, quarter: -0.02, halfYear: 0.01);

        var strongScore = FactorRingEngine.Compute(strong, Opts).RingDimensions
            .FirstOrDefault(d => d.Name == "MomentumPillar")?.Score;
        var weakScore = FactorRingEngine.Compute(weak, Opts).RingDimensions
            .FirstOrDefault(d => d.Name == "MomentumPillar")?.Score;

        strongScore.Should().BeGreaterThan(weakScore!.Value);
    }

    // ── CONVICTION PILLAR ─────────────────────────────────────────────────────────

    [Fact]
    public void ConvictionPillar_StrongBuyLowShortInst50pct_HighScore()
    {
        var data = ConvictionData(
            label: "Strong Buy", buy: 15, hold: 2, sell: 0,
            shortFloat: 0.02, instOwnership: 0.55);

        var result = FactorRingEngine.Compute(data, Opts);
        var conviction = result.RingDimensions.FirstOrDefault(d => d.Name == "ConvictionPillar");

        conviction.Should().NotBeNull();
        conviction!.Score.Should().BeGreaterThan(60);
    }

    [Fact]
    public void ConvictionPillar_SellHeavyHighShort_LowScore()
    {
        var data = ConvictionData(
            label: "Strong Sell", buy: 1, hold: 3, sell: 10,
            shortFloat: 0.35, instOwnership: 0.90);

        var result = FactorRingEngine.Compute(data, Opts);
        var conviction = result.RingDimensions.FirstOrDefault(d => d.Name == "ConvictionPillar");

        conviction.Should().NotBeNull();
        conviction!.Score.Should().BeLessThan(40);
    }

    [Fact]
    public void ConvictionPillar_NullFinviz_DegradeGracefully()
    {
        var data = ConvictionData(label: "Moderate Buy", buy: 8, hold: 3, sell: 1,
            shortFloat: null, instOwnership: null);

        var result = FactorRingEngine.Compute(data, Opts);
        var conviction = result.RingDimensions.FirstOrDefault(d => d.Name == "ConvictionPillar");

        // Still scores from label + analyst ratio
        conviction.Should().NotBeNull();
        conviction!.Coverage.Should().BeLessThan(100);
    }

    // ── GROWTH PILLAR ─────────────────────────────────────────────────────────────

    [Fact]
    public void GrowthPillar_StrongEdgarCagr_HighScore()
    {
        var data = GrowthData(
            epsBeatStreak: 5, revBeatStreak: 4,
            revCagr: 0.25, epsCagr: 0.30,
            epsSurprise: 0.12);

        var result = FactorRingEngine.Compute(data, Opts);
        var growth = result.RingDimensions.FirstOrDefault(d => d.Name == "GrowthPillar");

        growth.Should().NotBeNull();
        growth!.Score.Should().BeGreaterThan(55);
    }

    [Fact]
    public void GrowthPillar_NullEdgar_CoverageDrops()
    {
        var data = GrowthData(epsBeatStreak: 4, revBeatStreak: 3,
            revCagr: null, epsCagr: null, epsSurprise: 0.08);

        var result = FactorRingEngine.Compute(data, Opts);
        var growth = result.RingDimensions.FirstOrDefault(d => d.Name == "GrowthPillar");

        growth.Should().NotBeNull();
        // RevenueCagr5Y + EpsCagr5Y leaves are null → coverage < 100%
        growth!.Coverage.Should().BeLessThan(100);
    }

    // ── QUALITY PILLAR ────────────────────────────────────────────────────────────

    [Fact]
    public void QualityPillar_HealthyEdgarAndFinviz_HighScore()
    {
        var data = QualityData(
            grossMargin: 0.65, netMargin: 0.20, roe: 0.30, fcfMargin: 0.18,
            debtTrend: -0.10, currentRatio: 2.0);

        var result = FactorRingEngine.Compute(data, Opts);
        var quality = result.RingDimensions.FirstOrDefault(d => d.Name == "QualityPillar");

        quality.Should().NotBeNull();
        quality!.Score.Should().BeGreaterThan(65);
    }

    [Fact]
    public void QualityPillar_NoEdgar_NullScore()
    {
        var data = new StockAnalysisData { Stock = AStock() };

        var result = FactorRingEngine.Compute(data, Opts);
        var quality = result.RingDimensions.FirstOrDefault(d => d.Name == "QualityPillar");

        // No EDGAR and no Finviz → all leaves null → null pillar
        quality.Should().BeNull();
    }

    // ── Ring score aggregation ────────────────────────────────────────────────────

    [Fact]
    public void OverallRingScore_AllPillarsPresent_Aggregates()
    {
        var data = FullRingData();
        var result = FactorRingEngine.Compute(data, Opts);

        result.OverallRingScore.Should().NotBeNull();
        result.OverallRingScore!.Score.Should().BeInRange(0, 100);
    }

    [Fact]
    public void ConvictionScore_Blends40Ring60Forward()
    {
        var data = FullRingData();
        var result = FactorRingEngine.Compute(data, Opts);

        if (result.OverallRingScore?.Score is double ring && result.ForwardMomentumScore?.Score is double fwd)
        {
            var expected = Math.Round(ring * 0.40 + fwd * 0.60, 1);
            result.ConvictionScore.Should().BeApproximately(expected, 0.2);
        }
        else
        {
            result.ConvictionScore.Should().Be(result.OverallRingScore?.Score);
        }
    }

    // ── Builder helpers ───────────────────────────────────────────────────────────

    private static StockAnalysisData MomentumData(
        double rs, double rsi, double relVol,
        double sma20, double sma50, double sma200, double highDist,
        double month, double quarter, double halfYear) =>
        new()
        {
            Stock    = AStock(),
            RsRating = rs,
            LatestFinviz = new FinvizSnapshot
            {
                Rsi14                  = rsi,
                RelativeVolume         = relVol,
                Sma20Distance          = sma20,
                Sma50Distance          = sma50,
                Sma200Distance         = sma200,
                FiftyTwoWeekHighDistance = highDist,
                PerfMonth              = month,
                PerfQuarter            = quarter,
                PerfHalfYear           = halfYear,
            },
        };

    private static StockAnalysisData ConvictionData(
        string label, int buy, int hold, int sell,
        double? shortFloat, double? instOwnership) =>
        new()
        {
            Stock = AStock(),
            TipRanksRatingHistory =
            [
                new TipRanksRating
                {
                    Date                   = DateOnly.FromDateTime(DateTime.Today),
                    AnalystConsensusLabel  = label,
                    AnalystBuyCount        = buy,
                    AnalystHoldCount       = hold,
                    AnalystSellCount       = sell,
                },
            ],
            LatestFinviz = shortFloat.HasValue || instOwnership.HasValue
                ? new FinvizSnapshot
                  {
                      ShortFloat           = shortFloat,
                      InstitutionalOwnership = instOwnership,
                  }
                : null,
        };

    private static StockAnalysisData GrowthData(
        int epsBeatStreak, int revBeatStreak,
        double? revCagr, double? epsCagr, double epsSurprise)
    {
        // Create records most-recent-first so the engine sees beats at the front
        var earnings = Enumerable.Range(0, Math.Max(epsBeatStreak, revBeatStreak))
            .Select(i => new TipRanksEarningsRecord
            {
                FiscalYear             = 2024,
                FiscalQuarter          = Math.Max(epsBeatStreak, revBeatStreak) - i,
                EpsSurprisePercent     = i < epsBeatStreak  ? 5.0 : -1.0,
                RevenueSurprisePercent = i < revBeatStreak  ? 3.0 : -1.0,
            }).ToList();

        return new StockAnalysisData
        {
            Stock           = AStock(),
            EarningsHistory = earnings,
            ZacksRatingHistory =
            [
                new ZacksRating { Date = DateOnly.FromDateTime(DateTime.Today), ZacksRank = 1, EpsLatestSurprise = (decimal)epsSurprise },
            ],
            EdgarMetrics = new EdgarMetrics
            {
                RevenueCagr5Y = revCagr,
                EpsCagr5Y     = epsCagr,
            },
        };
    }

    private static StockAnalysisData QualityData(
        double grossMargin, double netMargin, double roe, double fcfMargin,
        double debtTrend, double currentRatio) =>
        new()
        {
            Stock        = AStock(),
            EdgarMetrics = new EdgarMetrics
            {
                GrossMarginLatest = grossMargin,
                NetMarginLatest   = netMargin,
                RoeTtm            = roe,
                FcfMarginLatest   = fcfMargin,
                DebtTrend         = debtTrend,
            },
            LatestFinviz = new FinvizSnapshot { CurrentRatio = (decimal)currentRatio },
        };

    private static StockAnalysisData FullRingData() =>
        new()
        {
            Stock    = AStock(),
            RsRating = 78,
            TipRanksRatingHistory =
            [
                new TipRanksRating
                {
                    Date                  = DateOnly.FromDateTime(DateTime.Today),
                    AnalystConsensusLabel = "Strong Buy",
                    AnalystBuyCount       = 14,
                    AnalystHoldCount      = 2,
                    AnalystSellCount      = 0,
                    SmartScore            = 8,
                    FundamentalScore      = 74,
                    PegRatio              = 1.1,
                    InvestorChange7Days   = 0.02,
                    InvestorChange30Days  = 0.015,
                },
            ],
            ZacksRatingHistory =
            [
                new ZacksRating { Date = DateOnly.FromDateTime(DateTime.Today), ZacksRank = 1, EpsLatestSurprise = 0.08m },
            ],
            EdgarMetrics = new EdgarMetrics
            {
                GrossMarginLatest = 0.62,
                NetMarginLatest   = 0.18,
                RoeTtm            = 0.28,
                FcfMarginLatest   = 0.15,
                DebtTrend         = -0.08,
                OcfNiRatio        = 1.2,
                FcfMarginSlope8Q  = 0.01,
                RevenueCagr5Y     = 0.18,
                EpsCagr5Y         = 0.22,
                PiotroskiScore    = 7,
            },
            LatestFinviz = new FinvizSnapshot
            {
                Rsi14                    = 58,
                RelativeVolume           = 1.8,
                Sma20Distance            = 0.04,
                Sma50Distance            = 0.07,
                Sma200Distance           = 0.14,
                FiftyTwoWeekHighDistance = -0.03,
                PerfMonth                = 0.08,
                PerfQuarter              = 0.16,
                PerfHalfYear             = 0.24,
                ShortFloat               = 0.03,
                InstitutionalOwnership   = 0.58,
                CurrentRatio             = 2.1m,
            },
        };
}
