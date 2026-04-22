using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Configuration;
using BullMonitor.Data.Analysis.Services;
using FluentAssertions;
using Xunit;

namespace BullMonitor.Data.Analysis.Tests.Scoring;

/// <summary>
/// Unit tests for short-interest signals in the <see cref="StockScoringEngine"/>.
///
/// Short interest is now modelled as the <c>ShortPressure</c> dimension — an inverted scored
/// dimension where a HIGH score means LOW short pressure (bullish) and a LOW score means heavy
/// short-side activity (bearish).  It is a proper weighted dimension that contributes to the
/// Overall score; it no longer mutates the <c>AnalystConviction</c> score post-hoc.
///
/// With only <c>ShortInterestPercent</c> set (no SVR, no previous SI, no FINRA data):
///   coveredWeight = 0.40 (ShortInterestLevel leaf only); totalDeclaredWeight = 1.00
///   missingFraction = 0.60  →  mult = 1 − 0.60^1.5 ≈ 0.535
///   SI =  5%  →  level = 0.80  →  leaf = 80  →  score ≈ 42.8
///   SI = 25%  →  level = 0.12  →  leaf = 12  →  score ≈  6.4
///   SI = 35%  →  level = 0.03  →  leaf =  3  →  score ≈  1.6
/// </summary>
public sealed class ShortInterestModifierTests
{
    private static readonly StockAnalysisOptions DefaultOptions = new();

    private static Stock SomeStock() => new() { Symbol = "TEST", Name = "Test Stock" };

    private static double? ShortPressureScore(decimal? shortInterestPercent, StockAnalysisOptions? options = null)
    {
        var data = new StockAnalysisData
        {
            Stock = SomeStock(),
            TipRanksRatingHistory = [new TipRanksRating { ShortInterestPercent = shortInterestPercent }],
        };

        return StockScoringEngine.Compute(data, options ?? DefaultOptions)
            .Dimensions.FirstOrDefault(d => d.Name == "ShortPressure")?.Score;
    }

    // ── ShortPressure: inverted score ─────────────────────────────────────────────

    [Fact]
    public void LowShortInterest_ProducesHighShortPressureScore()
    {
        // 5% SI → ShortInterestLevel=0.80 → leaf=80; coverage mult≈0.535 → score≈42.8
        var score = ShortPressureScore(0.05m);

        score.Should().HaveValue();
        score!.Value.Should().BeApproximately(42.8, precision: 0.5);
        score.Value.Should().BeGreaterThan(30.0, "low SI = minimal bearish pressure = bullish");
    }

    [Fact]
    public void HighShortInterest_ProducesLowShortPressureScore()
    {
        // 25% SI → ShortInterestLevel=0.12 → leaf=12; coverage mult≈0.535 → score≈6.4
        var score = ShortPressureScore(0.25m);

        score.Should().HaveValue();
        score!.Value.Should().BeApproximately(6.4, precision: 0.5);
        score.Value.Should().BeLessThan(15.0, "high SI = heavy bearish pressure = bearish");
    }

    [Fact]
    public void VeryHighShortInterest_ProducesVeryLowShortPressureScore()
    {
        // 35% SI → ShortInterestLevel=0.03 → leaf=3; coverage mult≈0.535 → score≈1.6
        var score = ShortPressureScore(0.35m);

        score.Should().HaveValue();
        score!.Value.Should().BeLessThan(5.0, "extreme SI = heavy bearish conviction from short-sellers");
    }

    [Fact]
    public void NoShortInterestData_ShortPressureDimensionIsNull()
    {
        var data = new StockAnalysisData { Stock = SomeStock() };

        var dimension = StockScoringEngine.Compute(data, DefaultOptions)
            .Dimensions.FirstOrDefault(d => d.Name == "ShortPressure");

        dimension.Should().BeNull("no SI data means no ShortPressure signal");
    }

    // ── Monotone ordering ─────────────────────────────────────────────────────────

    [Fact]
    public void ShortInterest_HigherShortInterest_LowerShortPressureScore()
    {
        var low = ShortPressureScore(0.05m)!.Value;
        var mid = ShortPressureScore(0.12m)!.Value;
        var high = ShortPressureScore(0.25m)!.Value;
        var vhigh = ShortPressureScore(0.35m)!.Value;

        low.Should().BeGreaterThan(mid);
        mid.Should().BeGreaterThan(high);
        high.Should().BeGreaterThan(vhigh);
    }

    // ── AnalystConviction is independent of short interest ────────────────────────

    [Fact]
    public void HighShortInterest_DoesNotModifyAnalystConviction()
    {
        // Unlike the old post-hoc modifier, SI no longer reduces AnalystConviction.
        // The same buy/hold/sell distribution produces the same AnalystConviction
        // score regardless of short interest level.
        var withoutSi = new StockAnalysisData
        {
            Stock = SomeStock(),
            TipRanksRatingHistory = [new TipRanksRating
            {
                AnalystBuyCount = 10, AnalystHoldCount = 2, AnalystSellCount = 0,
                AnalystConsensusLabel = "Strong Buy", ShortInterestPercent = null,
            }],
        };
        var withHighSi = new StockAnalysisData
        {
            Stock = SomeStock(),
            TipRanksRatingHistory = [new TipRanksRating
            {
                AnalystBuyCount = 10, AnalystHoldCount = 2, AnalystSellCount = 0,
                AnalystConsensusLabel = "Strong Buy", ShortInterestPercent = 0.40m,
            }],
        };

        var convictionWithout = StockScoringEngine.Compute(withoutSi, DefaultOptions)
            .Dimensions.FirstOrDefault(d => d.Name == "AnalystConviction")?.Score;
        var convictionWith = StockScoringEngine.Compute(withHighSi, DefaultOptions)
            .Dimensions.FirstOrDefault(d => d.Name == "AnalystConviction")?.Score;

        convictionWith.Should().BeApproximately(convictionWithout!.Value, precision: 0.1,
            "SI is captured in ShortPressure dimension — AnalystConviction is unaffected");
    }

    // ── ShortPressure contributes to Overall ──────────────────────────────────────

    [Fact]
    public void HighShortInterest_LowersOverallScore_ViaDimension()
    {
        // Lower SI → higher ShortPressure score → higher geometric mean Overall.
        var lowSi = new StockAnalysisData
        {
            Stock = SomeStock(),
            TipRanksRatingHistory = [new TipRanksRating
            {
                AnalystBuyCount = 10, AnalystHoldCount = 2, AnalystSellCount = 0,
                AnalystConsensusLabel = "Strong Buy", ShortInterestPercent = 0.05m,
            }],
        };
        var highSi = new StockAnalysisData
        {
            Stock = SomeStock(),
            TipRanksRatingHistory = [new TipRanksRating
            {
                AnalystBuyCount = 10, AnalystHoldCount = 2, AnalystSellCount = 0,
                AnalystConsensusLabel = "Strong Buy", ShortInterestPercent = 0.35m,
            }],
        };

        var overallLow = StockScoringEngine.Compute(lowSi, DefaultOptions).Dimensions.FirstOrDefault(d => d.Name == "Overall")?.Score;
        var overallHigh = StockScoringEngine.Compute(highSi, DefaultOptions).Dimensions.FirstOrDefault(d => d.Name == "Overall")?.Score;

        overallLow.Should().BeGreaterThan(overallHigh!.Value,
            "high SI drags Overall down through the ShortPressure dimension");
    }
}
