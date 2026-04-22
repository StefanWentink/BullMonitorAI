using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Configuration;
using BullMonitor.Data.Analysis.Services;
using FluentAssertions;
using Xunit;

namespace BullMonitor.Data.Analysis.Tests.Scoring;

/// <summary>
/// Unit tests for the AI Insight scoring dimension in <see cref="StockScoringEngine"/>.
///
/// Leaf weights (total 1.15):
///   AiScore        = 0.40  (primary anchor, 0–100 → 0–1)
///   AiFinancial    = 0.20
///   AiTechnical    = 0.20
///   AiValuation    = 0.20
///   AiEarningsCall = 0.15
///
/// Returns null when TipRanksRating is null.
/// Returns null when TipRanksRating is present but ALL five AI score fields are null.
///
/// AiScore-only coverage: covered=0.40, missingFraction=0.75/1.15=0.652
///   mult = 1 − 0.652^1.5 ≈ 0.473
///   score = 80 × 0.473 = 37.9
/// </summary>
public sealed class AiInsightScoreTests
{
    private static readonly StockAnalysisOptions DefaultOptions = new();

    private static Stock SomeStock() => new() { Symbol = "TEST", Name = "Test Stock" };

    // ── Null guards ───────────────────────────────────────────────────────────────

    [Fact]
    public void NullTipRanks_ReturnsAiInsightNull()
    {
        var data = new StockAnalysisData { Stock = SomeStock() };

        Dimension(data).Should().BeNull();
    }

    [Fact]
    public void TipRanksPresent_AllAiScoresNull_ReturnsAiInsightNull()
    {
        // TipRanksRating exists but all 5 AI score fields are null → all leaves null
        var data = new StockAnalysisData
        {
            Stock = SomeStock(),
            TipRanksRatingHistory = [new TipRanksRating
            {
                SmartScore = 8,  // non-AI field — does not contribute to AiInsight
            }],
        };

        Dimension(data).Should().BeNull();
    }

    // ── AiScore only (single-leaf coverage) ──────────────────────────────────────

    [Theory]
    [InlineData(80, 37.9)]   // 80/100=0.80 → leaf=80; covered=0.40/1.15; mult≈0.473 → 37.9
    [InlineData(50, 23.7)]   // 50/100=0.50 → leaf=50; mult≈0.473 → 23.7
    [InlineData(0, 0.0)]   // 0/100=0    → leaf=0;  score=0.0
    public void AiScoreOnly_ReturnsExpectedScore(int aiScore, double expected)
    {
        var data = new StockAnalysisData
        {
            Stock = SomeStock(),
            TipRanksRatingHistory = [new TipRanksRating { AiScore = aiScore }],
        };

        Dimension(data)!.Value.Should().BeApproximately(expected, precision: 0.3);
    }

    [Fact]
    public void AiScore_HighValue_ScoresHigherThanLow()
    {
        var high = DataWithAiScoreOnly(90);
        var low = DataWithAiScoreOnly(20);

        Dimension(high)!.Value.Should().BeGreaterThan(Dimension(low)!.Value);
    }

    // ── Full AI profile ───────────────────────────────────────────────────────────

    [Fact]
    public void AllAiScoresAt100_ReturnsOneHundred()
    {
        // All 5 leaves=100, all covered (1.15), mult=1.0 → 100.0
        var data = new StockAnalysisData
        {
            Stock = SomeStock(),
            TipRanksRatingHistory = [new TipRanksRating
            {
                AiScore = 100, AiFinancialScore = 100, AiTechnicalScore = 100,
                AiValuationScore = 100, AiEarningsCallScore = 100,
            }],
        };

        Dimension(data)!.Value.Should().BeApproximately(100.0, precision: 0.1);
    }

    [Fact]
    public void AllAiScoresAt50_ReturnsFifty()
    {
        // All leaves=50, all covered, mult=1.0 → 50.0
        var data = new StockAnalysisData
        {
            Stock = SomeStock(),
            TipRanksRatingHistory = [new TipRanksRating
            {
                AiScore = 50, AiFinancialScore = 50, AiTechnicalScore = 50,
                AiValuationScore = 50, AiEarningsCallScore = 50,
            }],
        };

        Dimension(data)!.Value.Should().BeApproximately(50.0, precision: 0.2);
    }

    [Fact]
    public void PartialAiCoverage_MoreLeaves_ScoresHigherThanFewer()
    {
        // AiScore=80 only vs AiScore=80 + AiFinancial=80 (same quality, more coverage)
        var single = new StockAnalysisData
        {
            Stock = SomeStock(),
            TipRanksRatingHistory = [new TipRanksRating { AiScore = 80 }],
        };
        var two = new StockAnalysisData
        {
            Stock = SomeStock(),
            TipRanksRatingHistory = [new TipRanksRating { AiScore = 80, AiFinancialScore = 80 }],
        };

        Dimension(two)!.Value.Should().BeGreaterThan(Dimension(single)!.Value);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────────

    private static double? Dimension(StockAnalysisData data, StockAnalysisOptions? options = null) =>
        StockScoringEngine.Compute(data, options ?? DefaultOptions)
            .Dimensions.FirstOrDefault(d => d.Name == "AiInsight")?.Score;

    private static StockAnalysisData DataWithAiScoreOnly(int aiScore) =>
        new() { Stock = SomeStock(), TipRanksRatingHistory = [new TipRanksRating { AiScore = aiScore }] };
}
