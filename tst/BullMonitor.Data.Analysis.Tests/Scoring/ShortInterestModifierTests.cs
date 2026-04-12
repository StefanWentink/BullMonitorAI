using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Configuration;
using BullMonitor.Data.Analysis.Services;
using FluentAssertions;
using Xunit;

namespace BullMonitor.Data.Analysis.Tests.Scoring;

/// <summary>
/// Unit tests for the short-interest modifier applied to the AnalystConviction dimension.
///
/// Thresholds (configurable, defaults):
///   below 10 %  → no adjustment
///   10 – 20 %   → score × (1 − 0.05) — mild bearish signal
///   20 – 30 %   → score × (1 − 0.15) — notable short pressure
///   above 30 %  → hard cap at 40 (heavy short interest overrides analyst optimism)
///
/// The modifier is applied BEFORE the overall roll-up and reads from TipRanksRating.ShortInterestPercent.
/// </summary>
public sealed class ShortInterestModifierTests
{
    private static readonly StockAnalysisOptions DefaultOptions = new();

    private static Stock SomeStock() => new() { Symbol = "TEST", Name = "Test Stock" };

    // ── Threshold boundaries ──────────────────────────────────────────────────────

    [Fact]
    public void BelowThreshold_NoAdjustment()
    {
        var without = ConvictionScore(shortInterest: null);
        var below = ConvictionScore(shortInterest: 0.05m);   // 5% — below 10% threshold

        below.Should().BeApproximately(without!.Value, precision: 0.01);
    }

    [Fact]
    public void ModerateShortInterest_ReducesScoreByFivePercent()
    {
        var baseScore = ConvictionScore(shortInterest: null)!.Value;
        var moderated = ConvictionScore(shortInterest: 0.12m)!.Value;  // 12% — moderate tier

        // Should be exactly 95% of the unmodified score
        moderated.Should().BeApproximately(Math.Round(baseScore * 0.95, 1), precision: 0.15);
        moderated.Should().BeLessThan(baseScore);
    }

    [Fact]
    public void HighShortInterest_ReducesScoreByFifteenPercent()
    {
        var baseScore = ConvictionScore(shortInterest: null)!.Value;
        var high = ConvictionScore(shortInterest: 0.25m)!.Value;  // 25% — high tier

        // Should be exactly 85% of the unmodified score
        high.Should().BeApproximately(Math.Round(baseScore * 0.85, 1), precision: 0.15);
        high.Should().BeLessThan(baseScore);
    }

    [Fact]
    public void VeryHighShortInterest_CapsScoreAtForty()
    {
        // A strong conviction stock (score well above 40) should be capped
        var capped = ConvictionScore(shortInterest: 0.35m)!.Value;  // 35% — very high tier

        capped.Should().BeApproximately(40.0, precision: 0.15);
    }

    [Fact]
    public void VeryHighShortInterest_LowConvictionStock_NotCappedHigher()
    {
        // A bearish stock (all sells) already scores near 0 — cap at 40 must not RAISE it
        var data = new StockAnalysisData
        {
            Stock = SomeStock(),
            LatestTipRanks = new TipRanksRating
            {
                AnalystBuyCount = 0,
                AnalystHoldCount = 0,
                AnalystSellCount = 10,
                AnalystConsensusLabel = "Strong Sell",
                ShortInterestPercent = 0.40m,
            },
        };

        var score = ConvictionDimension(data)!.Value;

        // Original score ≈ 2.0 — hard cap at 40 should not increase it
        score.Should().BeLessThan(10.0);
    }

    // ── Monotone ordering ─────────────────────────────────────────────────────────

    [Fact]
    public void ShortInterest_HigherShortInterest_LowerOrEqualConvictionScore()
    {
        var none = ConvictionScore(shortInterest: null)!.Value;
        var moderate = ConvictionScore(shortInterest: 0.12m)!.Value;
        var high = ConvictionScore(shortInterest: 0.25m)!.Value;
        var cap = ConvictionScore(shortInterest: 0.35m)!.Value;

        none.Should().BeGreaterThanOrEqualTo(moderate);
        moderate.Should().BeGreaterThanOrEqualTo(high);
        cap.Should().BeApproximately(40.0, precision: 0.15);
    }

    // ── Configurable thresholds ───────────────────────────────────────────────────

    [Fact]
    public void CustomThreshold_LowerModerateThreshold_FiresEarlier()
    {
        var defaultOptions = new StockAnalysisOptions { ShortInterestModerateThreshold = 0.10 };
        var strictOptions = new StockAnalysisOptions { ShortInterestModerateThreshold = 0.05 };

        // 7% SI: no effect with default (≥10% threshold), but fires with strict (≥5% threshold)
        var defaultScore = ConvictionScore(shortInterest: 0.07m, options: defaultOptions)!.Value;
        var strictScore = ConvictionScore(shortInterest: 0.07m, options: strictOptions)!.Value;

        strictScore.Should().BeLessThan(defaultScore);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────────

    private static double? ConvictionScore(decimal? shortInterest, StockAnalysisOptions? options = null) =>
        ConvictionDimension(BuildData(shortInterest), options);

    private static double? ConvictionDimension(StockAnalysisData data, StockAnalysisOptions? options = null) =>
        StockScoringEngine.Compute(data, options ?? DefaultOptions)
            .Dimensions.FirstOrDefault(d => d.Name == "AnalystConviction")?.Score;

    /// <summary>Builds a stock with strong conviction (16/4/2 "Strong Buy") + optional SI.</summary>
    private static StockAnalysisData BuildData(decimal? shortInterest) =>
        new()
        {
            Stock = SomeStock(),
            LatestTipRanks = new TipRanksRating
            {
                AnalystBuyCount = 16,
                AnalystHoldCount = 4,
                AnalystSellCount = 2,
                AnalystConsensusLabel = "Strong Buy",
                ShortInterestPercent = shortInterest,
            },
        };
}
