using BullMonitor.Data.Analysis.Models;

namespace BullMonitor.Data.Analysis.Extensions;

internal static class StockDimensionExtensions
{
    /// <summary>
    /// Projects a flat <see cref="ScoreDimension"/> list (as returned by
    /// <see cref="Services.StockScoringEngine.Compute"/>) into a <see cref="StockScores"/> record
    /// for use in list/summary views.
    /// </summary>
    internal static StockScores ToStockScores(
        this IReadOnlyList<ScoreDimension> dimensions,
        InvestmentProfile profile,
        double? foundationScore,
        double? opportunityScore,
        IReadOnlyList<ConvictionModifier>? convictionModifiers = null,
        double? analystUpsidePercent = null,
        int? daysUntilEarnings = null,
        int? epsBeatStreak = null,
        double? scoreVelocity = null,
        BullMonitor.Data.Analysis.Configuration.StockAnalysisOptions? options = null,
        decimal? shortInterestPercent = null,
        double? shortRatioDays = null,
        decimal? shortChangePercent = null,
        int? insiderBuyCount3M = null,
        int? insiderSellCount3M = null,
        double? insiderActivityScore = null,
        double? shortPressureScore = null,
        FourPillarResult? fourPillar = null)
    {
        // Velocity-based early exit: fire before absolute thresholds are breached.
        // Requires a negative velocity exceeding the configured drop threshold AND no
        // concurrent positive profile classification (long/medium/quick).
        if (scoreVelocity is double vel
            && vel <= -(options?.ExitSignalVelocityThreshold ?? 8.0)
            && !profile.IsLongTermBuy
            && !profile.IsMediumTermBuy
            && !profile.IsQuickWin)
        {
            var windowDays = options?.ScoreVelocityWindowDays ?? 14;
            profile = profile with
            {
                IsExitSignal = true,
                ExitReason = $"Score dropped {-vel:F1} points in the last {windowDays} days — deterioration is accelerating. Consider reducing exposure.",
            };
        }

        // Resolve a score by dimension name, mapping ring engine names to their legacy equivalents
        // so both the legacy and ring engines populate the same StockScores columns.
        double? Score(string legacyName) => legacyName switch
        {
            "Overall"           => dimensions.FirstOrDefault(d => d.Name is "Overall" or "OverallRingScore")?.Score,
            "AnalystConviction" => dimensions.FirstOrDefault(d => d.Name is "AnalystConviction" or "ConvictionPillar")?.Score,
            "Momentum"          => dimensions.FirstOrDefault(d => d.Name is "Momentum" or "MomentumPillar")?.Score,
            "Fundamental"       => dimensions.FirstOrDefault(d => d.Name is "Fundamental" or "QualityPillar")?.Score,
            "Growth"            => dimensions.FirstOrDefault(d => d.Name is "Growth" or "GrowthPillar")?.Score,
            "Sentiment"         => dimensions.FirstOrDefault(d => d.Name is "Sentiment" or "SmartMoneyBridge")?.Score,
            "Execution"         => dimensions.FirstOrDefault(d => d.Name is "Execution" or "EstimateEngineBridge")?.Score,
            _                   => dimensions.FirstOrDefault(d => d.Name == legacyName)?.Score,
        };

        return new StockScores
        {
            OverallScore           = Score("Overall"),
            AnalystConvictionScore = Score("AnalystConviction"),
            MomentumScore          = Score("Momentum"),
            FundamentalScore       = Score("Fundamental"),
            GrowthScore            = Score("Growth"),
            IncomeScore            = Score("Income"),
            SentimentScore         = Score("Sentiment"),
            AiInsightScore         = Score("AiInsight"),
            InsiderActivityScore   = insiderActivityScore ?? Score("InsiderActivity"),
            ShortPressureScore     = shortPressureScore   ?? Score("ShortPressure"),
            ExecutionScore         = Score("Execution"),
            BuyAdvice              = dimensions.ToBuyAdvice(),
            InvestmentProfile      = profile,
            FoundationScore        = foundationScore,
            OpportunityScore       = opportunityScore,
            ConvictionModifiers    = convictionModifiers ?? [],
            FourPillar             = fourPillar,
            Narrative              = BuildNarrative(
                                        profile,
                                        Score("Overall"),
                                        Score("Momentum"),
                                        Score("AnalystConviction"),
                                        analystUpsidePercent,
                                        daysUntilEarnings,
                                        epsBeatStreak),
            ShortInterestPercent   = shortInterestPercent,
            ShortRatioDays         = shortRatioDays,
            ShortChangePercent     = shortChangePercent,
            InsiderBuyCount3M      = insiderBuyCount3M,
            InsiderSellCount3M     = insiderSellCount3M,
        };
    }

    /// <summary>
    /// Derives a buy-advice label from the Overall dimension score (stretched scale).
    /// Thresholds adjusted for the 1.20× stretch applied above score 50:
    /// raw ≥72.5 → stretched ≥77 → "Strong Buy"; raw ≥64 → stretched ≥77... see StretchOverallScore.
    /// </summary>
    internal static string ToBuyAdvice(this IReadOnlyList<ScoreDimension> dimensions)
    {
        var overall = dimensions.FirstOrDefault(d => d.Name is "Overall" or "OverallRingScore")?.Score;
        return overall switch
        {
            null    => "Unknown",
            < 30.0  => "Strong Sell",
            < 45.0  => "Sell",
            < 60.0  => "Hold",
            < 78.0  => "Buy",
            _       => "Strong Buy",
        };
    }

    // ── Narrative ─────────────────────────────────────────────────────────────────
    // Plain-language summary of the strongest investment signal for the stock.
    // Written to be readable in a tooltip or notification without financial jargon.

    private static string? BuildNarrative(
        InvestmentProfile profile,
        double? overallScore,
        double? momentumScore,
        double? convictionScore,
        double? analystUpsidePercent,
        int? daysUntilEarnings,
        int? epsBeatStreak)
    {
        if (overallScore is null) return null;

        // Exit signal always shown first — actionable warning for existing holders.
        if (profile.IsExitSignal && profile.ExitReason is not null)
            return $"⚠️ Exit signal \u2014 {profile.ExitReason}";

        // Lead with the strongest positive signal.
        var lead = profile switch
        {
            { IsDiamond: true }                                => "💎 Diamond",
            { IsQuickWin: true, IsMediumTermBuy: true }        => "🎯 Confirmed catalyst play",
            { IsQuickWin: true }                               => "⚡ Quick win setup",
            { IsMediumTermBuy: true, IsLongTermBuy: true }     => "📈 High-conviction medium-term buy",
            { IsMediumTermBuy: true }                          => "📈 Catalyst building",
            { IsLongTermBuy: true }                            => "🏛️ Long-term quality stock",
            { IsSqueezeSetup: true }                           => "🔥 Short squeeze setup",
            _ => null,
        };

        if (lead is null)
        {
            return overallScore switch
            {
                >= 60 => $"Hold — no strong catalyst yet. Overall score: {overallScore:F0}/100.",
                >= 45 => $"Cautious hold — score weakening ({overallScore:F0}/100). Watch for deterioration.",
                _     => $"Weak setup ({overallScore:F0}/100). Consider reducing exposure.",
            };
        }

        // Build a supporting detail sentence from available data points.
        var detail = new List<string>();
        if (momentumScore.HasValue)
            detail.Add($"momentum {momentumScore.Value:F0}/100");
        if (convictionScore.HasValue)
            detail.Add($"analyst conviction {convictionScore.Value:F0}/100");
        if (analystUpsidePercent is double up && up > 0)
            detail.Add($"{up * 100:F0}% analyst upside");
        if (epsBeatStreak is int streak && streak >= 3)
            detail.Add($"{streak} consecutive EPS beats");
        if (profile.HedgeFundAccumulating)
            detail.Add("hedge funds accumulating");
        if (daysUntilEarnings is int due && due <= 14)
            detail.Add($"⚠️ earnings in {due} days");

        return detail.Count > 0
            ? $"{lead}: {string.Join(", ", detail)}."
            : $"{lead}.";
    }
}
