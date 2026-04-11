using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Configuration;
using BullMonitor.Data.Analysis.Services;
using FluentAssertions;
using Xunit;

namespace BullMonitor.Data.Analysis.Tests.Scoring;

/// <summary>
/// Unit tests for the analyst conviction scoring logic inside <see cref="StockScoringEngine"/>.
///
/// Scoring formula — four weighted components (null when data missing):
///   zacks      = (5 − rank) / 4  or null when Zacks absent              (weight 0.25)
///   label      = ConsensusLabelToScore(label)                           (weight 0.25)
///   ratio      = (buy + 0.5×hold) / (buy + hold + SellPenaltyFactor×sell)   (weight 0.50)
///              × min(1, sqrt(total / AnalystCoverageReference)) [coverage discount]
///              null when counts are absent
///   wallstreet = averaged FMP + Yahoo ratios (null when absent)         (weight 0.25)
///
/// When only TipRanks data is provided (Zacks=null, wallstreet=null):
///   totalDeclaredWeight = 1.25, coveredWeight = 0.75 → missingFraction = 0.40
///   coverageMultiplier  = 1 − 0.40^1.5 ≈ 0.747
///   AnalystConvictionScore = normalizedScore × 0.747 × 100
///
/// Default options: SellPenaltyFactor = 2.0, AnalystCoverageReference = 12.
/// </summary>
public sealed class AnalystConvictionScoreTests
{
    private static readonly StockAnalysisOptions DefaultOptions = new();

    // ── Helpers ───────────────────────────────────────────────────────────────────

    private static Stock SomeStock() => new() { Symbol = "TEST", Name = "Test Stock" };

    /// <summary>
    /// Runs <see cref="StockScoringEngine.Compute"/> with only TipRanks data set
    /// (Zacks, FMP, Yahoo all null) and returns the <c>AnalystConvictionScore</c>.
    /// Zacks is null; wallstreet is null; totalDeclaredWeight = 1.25, coveredWeight = 0.75.
    /// </summary>
    private static double? ScoreFor(int buy, int hold, int sell, string? label,
        StockAnalysisOptions? options = null)
    {
        var data = new StockAnalysisData
        {
            Stock = SomeStock(),
            LatestTipRanks = new TipRanksRating
            {
                AnalystBuyCount = buy,
                AnalystHoldCount = hold,
                AnalystSellCount = sell,
                AnalystConsensusLabel = label,
            },
        };

        return StockScoringEngine.Compute(data, options ?? DefaultOptions).Dimensions.FirstOrDefault(d => d.Name == "AnalystConviction")?.Score;
    }

    // ── Coverage hierarchy ────────────────────────────────────────────────────────
    // Validates: 16/4/2 > 8/2/1 > 3/1/0 even though the three have different ratios.
    // All three use "Strong Buy" label so label is held constant across the cases.

    [Fact]
    public void Coverage_HighCoverage_ScoresHigherThanMediumCoverage()
    {
        // 16/4/2: total=22, coverage=1.0 (above reference)
        var highCoverage = ScoreFor(16, 4, 2, "Strong Buy");

        // 8/2/1: total=11, coverage≈0.957
        var mediumCoverage = ScoreFor(8, 2, 1, "Strong Buy");

        highCoverage.Should().BeGreaterThan(mediumCoverage!.Value);
    }

    [Fact]
    public void Coverage_MediumCoverage_ScoresHigherThanThinCoverage()
    {
        // 8/2/1: total=11, coverage≈0.957
        var mediumCoverage = ScoreFor(8, 2, 1, "Strong Buy");

        // 3/1/0: total=4, coverage≈0.577 — same near-perfect ratio, heavy discount
        var thinCoverage = ScoreFor(3, 1, 0, "Strong Buy");

        mediumCoverage.Should().BeGreaterThan(thinCoverage!.Value);
    }

    // ── Absolute score expectations ───────────────────────────────────────────────
    // Expected values are derived from the exact formula above.

    [Theory]
    [InlineData(16, 4,  2, "Strong Buy",  62.3)]  // norm=0.833, missingFraction=0.40, mult≈0.747 → 0.833×0.747×100
    [InlineData( 8, 2,  1, "Strong Buy",  60.7)]  // norm=0.812, missingFraction=0.40, mult≈0.747 → 0.812×0.747×100
    [InlineData( 3, 1,  0, "Strong Buy",  50.1)]  // norm=0.670, missingFraction=0.40, mult≈0.747 → 0.670×0.747×100
    [InlineData(10, 4,  6, "Hold",        35.4)]  // norm=0.474, missingFraction=0.40, mult≈0.747 → 0.474×0.747×100
    [InlineData(10, 0,  0, "Strong Buy",  70.4)]  // norm=0.942, missingFraction=0.40, mult≈0.747 → 0.942×0.747×100
    [InlineData( 0, 0, 10, "Strong Sell",  1.2)]  // norm=0.017, missingFraction=0.40, mult≈0.747 → 0.017×0.747×100
    [InlineData( 0, 10, 0, "Hold",        35.2)]  // norm=0.471, missingFraction=0.40, mult≈0.747 → 0.471×0.747×100
    public void AnalystConviction_TipRanksOnly_ReturnsExpectedScore(
        int buy, int hold, int sell, string label, double expected)
    {
        var score = ScoreFor(buy, hold, sell, label);

        score.Should().HaveValue();
        score!.Value.Should().BeApproximately(expected, precision: 0.15);
    }

    // ── Sell asymmetry ────────────────────────────────────────────────────────────

    [Fact]
    public void SellAsymmetry_FewSellsSignificantlyReduceScore()
    {
        // 10/4/0 — no sells, 14 analysts
        var noCells = ScoreFor(10, 4, 0, "Strong Buy");

        // 10/4/2 — same buy/hold count but 2 sells
        var withSells = ScoreFor(10, 4, 2, "Strong Buy");

        // 2 sells should produce a meaningful reduction (at least 5 points)
        // 10/4/0 → ≈67.6, 10/4/2 → ≈58.1 → diff ≈9.5
        noCells!.Value.Should().BeGreaterThan(withSells!.Value + 5.0);
    }

    [Fact]
    public void SellAsymmetry_HighSellCount_PushesScoreBelowHold()
    {
        // 8 buys, 2 holds, 6 sells — sell signals outweigh buys after penalty
        var score = ScoreFor(8, 2, 6, "Hold");

        // Should score well below the "Buy" threshold (60)
        score!.Value.Should().BeLessThan(55.0);
    }

    // ── Configurable parameters ───────────────────────────────────────────────────

    [Fact]
    public void SellPenaltyFactor_HigherPenalty_ScoresLowerOnSellHeavyPortfolio()
    {
        var optionsDefault = new StockAnalysisOptions { SellPenaltyFactor = 2.0 };
        var optionsAggressive = new StockAnalysisOptions { SellPenaltyFactor = 3.0 };

        // SAGT: 10 buy / 4 hold / 6 sell — more aggressive penalty should reduce score
        var defaultScore = ScoreFor(10, 4, 6, "Hold", optionsDefault);
        var aggressiveScore = ScoreFor(10, 4, 6, "Hold", optionsAggressive);

        // penalty=2 → ≈35.4, penalty=3 → ≈31.1 (higher penalty → lower score — monotone)
        aggressiveScore!.Value.Should().BeLessThan(defaultScore!.Value);
    }

    [Fact]
    public void AnalystCoverageReference_HigherReference_ScoresLowerForSameCount()
    {
        var optionsLenient = new StockAnalysisOptions { AnalystCoverageReference = 6 };
        var optionsStrict = new StockAnalysisOptions { AnalystCoverageReference = 20 };

        // 8/2/1 — 11 analysts total
        var lenientScore = ScoreFor(8, 2, 1, "Strong Buy", optionsLenient);
        var strictScore = ScoreFor(8, 2, 1, "Strong Buy", optionsStrict);

        // Stricter reference means smaller coverage factor → lower score
        strictScore!.Value.Should().BeLessThan(lenientScore!.Value);
    }

    // ── Label-only fallback ───────────────────────────────────────────────────────

    [Fact]
    public void LabelOnly_NoCountData_ReturnsLabelAnchoredPenalizedScore()
    {
        // Only label is present; zacks=null, ratio=null, wallstreet=null
        // coveredWeight=0.25, missingFraction=0.80, coverageMultiplier=1−0.80^1.5≈0.284
        // result = 1.00 × 0.284 × 100 ≈ 28.4
        var data = new StockAnalysisData
        {
            Stock = SomeStock(),
            LatestTipRanks = new TipRanksRating
            {
                AnalystBuyCount = null,
                AnalystHoldCount = null,
                AnalystSellCount = null,
                AnalystConsensusLabel = "Strong Buy",
            },
        };
        var conviction = StockScoringEngine.Compute(data, DefaultOptions).Dimensions
            .FirstOrDefault(d => d.Name == "AnalystConviction");

        conviction.Should().NotBeNull();
        conviction!.Score.Should().HaveValue();
        conviction.Score!.Value.Should().BeApproximately(28.4, precision: 0.15);
    }

    [Fact]
    public void NoData_AllNull_ReturnsNullConvictionScore()
    {
        // All components null → coveredWeight = 0 → WeightedDimensionScore returns null
        var data = new StockAnalysisData { Stock = SomeStock() };

        var conviction = StockScoringEngine.Compute(data, DefaultOptions).Dimensions
            .FirstOrDefault(d => d.Name == "AnalystConviction");

        conviction.Should().BeNull();
    }
}
