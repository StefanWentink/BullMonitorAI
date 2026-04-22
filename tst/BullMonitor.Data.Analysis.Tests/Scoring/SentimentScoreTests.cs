using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Configuration;
using BullMonitor.Data.Analysis.Services;
using FluentAssertions;
using Xunit;

namespace BullMonitor.Data.Analysis.Tests.Scoring;

/// <summary>
/// Unit tests for the Sentiment scoring dimension in <see cref="StockScoringEngine"/>.
///
/// Leaf weights (total 1.00):
///   SmartScore       = 0.35  (1–10 mapped to 0–1 via (ss−1)/9)
///   NewsSentiment    = 0.25  (news score × BloggerCountFactor; buzz>1.0&amp;nss>0.5 → ×1.1 capped)
///   BloggerSignal    = 0.20  (positive ratio × BloggerCountFactor)
///   InvestorActivity = 0.20  (TipRanks investor score 0–1)
///
/// Returns null when TipRanksRating is null.
/// Returns null when TipRanksRating is present but ALL leaf fields are null.
///
/// BloggerCountFactor: total≤0 → 0.6 (floor); total≥15 → 1.0 (full confidence).
///   factor = 0.6 + 0.4 × sqrt(clamp((total−3)/12, 0, 1))
///
/// SmartScore=10 only: covered=0.35, missingFraction=0.65
///   mult = 1 − 0.65^1.5 ≈ 0.476
///   score = 100 × 0.476 = 47.6
/// </summary>
public sealed class SentimentScoreTests
{
    private static readonly StockAnalysisOptions DefaultOptions = new();

    private static Stock SomeStock() => new() { Symbol = "TEST", Name = "Test Stock" };

    // ── Null guards ───────────────────────────────────────────────────────────────

    [Fact]
    public void NullTipRanks_ReturnsSentimentNull()
    {
        var data = new StockAnalysisData { Stock = SomeStock() };

        Dimension(data).Should().BeNull();
    }

    [Fact]
    public void TipRanksPresent_AllFieldsNull_ReturnsSentimentNull()
    {
        // TipRanksRating exists but all 4 leaf fields are null → all leaves null → null
        var data = new StockAnalysisData
        {
            Stock = SomeStock(),
            TipRanksRatingHistory = [new TipRanksRating()],
        };

        Dimension(data).Should().BeNull();
    }

    // ── SmartScore extremes ───────────────────────────────────────────────────────

    [Theory]
    [InlineData(10, 47.6)]  // (10-1)/9=1.0 → leaf=100; covered=0.35; mult≈0.476 → 47.6
    [InlineData(1, 0.0)]  // (1-1)/9=0.0  → leaf=0;   covered=0.35; mult≈0.476 →  0.0
    public void SmartScoreOnly_ReturnsExpectedScore(int smartScore, double expected)
    {
        var data = new StockAnalysisData
        {
            Stock = SomeStock(),
            TipRanksRatingHistory = [new TipRanksRating { SmartScore = smartScore }],
        };

        Dimension(data)!.Value.Should().BeApproximately(expected, precision: 0.3);
    }

    [Fact]
    public void SmartScore_Ten_ScoresHigherThanFive()
    {
        var top = DataWithSmartScore(10);
        var mid = DataWithSmartScore(5);

        Dimension(top)!.Value.Should().BeGreaterThan(Dimension(mid)!.Value);
    }

    // ── BloggerCountFactor ────────────────────────────────────────────────────────

    [Fact]
    public void BloggerSignal_ThinCoverage_ScoresLowerThanThickCoverage()
    {
        // Same positive ratio (0.80) but different blogger count
        // Thin: 2 bloggers → factor ≈ 0.62
        var thin = DataWithBloggers(positiveRatio: 0.80, positive: 1, negative: 1);

        // Thick: 20 bloggers → factor = 1.0 (clamped)
        var thick = DataWithBloggers(positiveRatio: 0.80, positive: 15, negative: 5);

        Dimension(thick)!.Value.Should().BeGreaterThan(Dimension(thin)!.Value);
    }

    [Fact]
    public void BloggerSignal_ZeroBloggers_UsesFloor()
    {
        // No blogger data → BloggerCountFactor returns 0.6 floor
        // BloggerRatioPositive=1.0 × 0.6 = 0.6 → leaf=60; covered=0.20/1.00=0.20
        // missingFraction=0.80, mult≈0.284 → 60×0.284=17.0
        var data = new StockAnalysisData
        {
            Stock = SomeStock(),
            TipRanksRatingHistory = [new TipRanksRating { BloggerRatioPositive = 1.0 }],
        };

        Dimension(data)!.Value.Should().BeApproximately(17.0, precision: 0.5);
    }

    // ── News buzz amplification ───────────────────────────────────────────────────

    [Fact]
    public void NewsSentiment_BuzzAmplification_ScoresHigherThanNoBuzz()
    {
        // Same sentiment score 0.8 but one has high buzz (>1.0) → amplified by 1.1
        var withBuzz = new StockAnalysisData
        {
            Stock = SomeStock(),
            TipRanksRatingHistory = [new TipRanksRating
            {
                NewsSentimentScore = 0.8, NewsBuzzRatio = 1.5,
            }],
        };
        var noBuzz = new StockAnalysisData
        {
            Stock = SomeStock(),
            TipRanksRatingHistory = [new TipRanksRating
            {
                NewsSentimentScore = 0.8, NewsBuzzRatio = null,
            }],
        };

        Dimension(withBuzz)!.Value.Should().BeGreaterThan(Dimension(noBuzz)!.Value);
    }

    // ── Full bullish sentiment ────────────────────────────────────────────────────

    [Fact]
    public void FullBullish_AllLeafsPremium_ReturnsHighScore()
    {
        // SmartScore=10(1.0), News=0.9×1.0, Blogger=0.9×1.0, InvestorScore=0.9
        // All covered; expected score ≈ (0.35×100+0.25×90+0.20×90+0.20×90)/1.00 = 91.0
        var data = new StockAnalysisData
        {
            Stock = SomeStock(),
            TipRanksRatingHistory = [new TipRanksRating
            {
                SmartScore = 10,
                NewsSentimentScore = 0.9,
                BloggerRatioPositive = 0.9,
                BloggerPositiveCount = 20, BloggerNegativeCount = 5,
                InvestorScore = 0.9,
            }],
        };

        Dimension(data)!.Value.Should().BeGreaterThan(80.0);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────────

    private static double? Dimension(StockAnalysisData data, StockAnalysisOptions? options = null) =>
        StockScoringEngine.Compute(data, options ?? DefaultOptions)
            .Dimensions.FirstOrDefault(d => d.Name == "Sentiment")?.Score;

    private static StockAnalysisData DataWithSmartScore(int ss) =>
        new() { Stock = SomeStock(), TipRanksRatingHistory = [new TipRanksRating { SmartScore = ss }] };

    private static StockAnalysisData DataWithBloggers(
        double positiveRatio, int positive, int negative) =>
        new()
        {
            Stock = SomeStock(),
            TipRanksRatingHistory = [new TipRanksRating
            {
                BloggerRatioPositive = positiveRatio,
                BloggerPositiveCount = positive,
                BloggerNegativeCount = negative,
            }],
        };
}
