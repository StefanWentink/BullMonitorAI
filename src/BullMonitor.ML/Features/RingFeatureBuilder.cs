using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Models;
using BullMonitor.ML.Data;

namespace BullMonitor.ML.Features;

/// <summary>
/// Converts a <see cref="StockAnalysisData"/> + <see cref="RingScoreResult"/> pair into a
/// <see cref="MlRingFeatureVector"/> for ring-outcome model training and inference.
///
/// Pure static — no I/O, no DI.
/// All missing values are encoded as <see cref="MlMissing.Value"/> (-1f) so FastTree's
/// built-in split-on-missing handling fires correctly.
/// </summary>
public static class RingFeatureBuilder
{
    private const float ScoreTrendClip = 5f; // pts/day

    public static MlRingFeatureVector Build(StockAnalysisData data, RingScoreResult ring)
    {
        var velocity = data.ScoreVelocity;
        var finviz   = data.LatestFinviz;
        var edgar    = data.EdgarMetrics;
        var fp       = ring.FourPillar;

        var pillarMap = ring.RingDimensions.ToDictionary(d => d.Name, d => d.Score);

        return new MlRingFeatureVector
        {
            // ── R: ring scores ────────────────────────────────────────────────
            ConvictionScore              = ScaleScore(ring.ConvictionScore),
            OverallRingScore             = ScaleScore(ring.OverallRingScore?.Score),
            MomentumPillar               = ScaleScore(pillarMap.GetValueOrDefault("Momentum")),
            ConvictionPillar             = ScaleScore(pillarMap.GetValueOrDefault("AnalystConviction")),
            GrowthPillar                 = ScaleScore(pillarMap.GetValueOrDefault("Growth")),
            QualityPillar                = ScaleScore(pillarMap.GetValueOrDefault("Quality")),
            SmartMoneyBridge             = ScaleScore(pillarMap.GetValueOrDefault("SmartMoney")),
            EstimateEngineBridge         = ScaleScore(pillarMap.GetValueOrDefault("EstimateEngine")),
            CompoundingQualityBridge     = ScaleScore(pillarMap.GetValueOrDefault("CompoundingQuality")),
            ValueCatalystBridge          = ScaleScore(pillarMap.GetValueOrDefault("ValueCatalyst")),
            ForwardMomentumScore         = ScaleScore(ring.ForwardMomentumScore?.Score),
            RingCoverage                 = ScaleRingCoverage(ring),
            ActiveForwardSignalsFraction = ring.ActiveForwardSignals / 7f,

            // ── V: velocity + RS ──────────────────────────────────────────────
            ScoreTrend = ScaleTrend(velocity?.ScoreTrend),
            RsRating   = data.RsRating.HasValue ? (float)(data.RsRating.Value / 100.0) : MlMissing.Value,

            // ── F: Finviz technicals ──────────────────────────────────────────
            Rsi14                = finviz?.Rsi14.HasValue    == true ? (float)(finviz.Rsi14!.Value    / 100.0)  : MlMissing.Value,
            ShortFloat           = finviz?.ShortFloat.HasValue == true ? ClipScale((float)finviz.ShortFloat!.Value, 0f, 0.50f) : MlMissing.Value,
            InstitutionalOwnership = finviz?.InstitutionalOwnership.HasValue == true ? ClipScale((float)finviz.InstitutionalOwnership!.Value, 0f, 1f) : MlMissing.Value,

            // ── E: EDGAR quality ──────────────────────────────────────────────
            FcfMargin = edgar?.FcfMarginLatest.HasValue == true ? ClipScale((float)edgar.FcfMarginLatest!.Value, -0.5f, 0.5f, -0.5f) : MlMissing.Value,
            RoeTtm    = edgar?.RoeTtm.HasValue          == true ? ClipScale((float)edgar.RoeTtm!.Value,          -1f,   1f,   -1f)   : MlMissing.Value,

            // ── P: Four-pillar scores ─────────────────────────────────────────
            FourPillarFoundation  = ScaleScore(fp?.FoundationScore),
            FourPillarTrajectory  = ScaleScore(fp?.TrajectoryScore),
            FourPillarTiming      = ScaleScore(fp?.TimingScore),
            FourPillarEnvironment = ScaleScore(fp?.EnvironmentScore),
            FourPillarConviction  = fp?.ConvictionScore.HasValue == true
                ? Math.Clamp((float)(fp.ConvictionScore!.Value / 120.0), 0f, 1f)
                : MlMissing.Value,
            // Foundation sub-pillars
            Profitability         = ScaleScore(fp?.ProfitabilityScore),
            FinancialHealth       = ScaleScore(fp?.FinancialHealthScore),
            CompetitivePosition   = ScaleScore(fp?.CompetitivePositionScore),
            QuarterlyMomentum     = ScaleScore(fp?.QuarterlyMomentumScore),
            // Trajectory sub-pillars
            EstimateRevisions     = ScaleScore(fp?.EstimateRevisionsScore),
            EarningsProof         = ScaleScore(fp?.EarningsProofScore),
            InstitutionalRecognition = ScaleScore(fp?.InstitutionalRecognitionScore),
            SmartMoneyPositioning = ScaleScore(fp?.SmartMoneyPositioningScore),
            // Timing sub-pillars
            FreshCatalysts        = ScaleScore(fp?.FreshCatalystsScore),
            SentimentShift        = ScaleScore(fp?.SentimentShiftScore),
            PriceLagDetection     = ScaleScore(fp?.PriceLagDetectionScore),
            // Environment sub-pillars
            TrendHealth           = ScaleScore(fp?.TrendHealthScore),
            VolumeDynamics        = ScaleScore(fp?.VolumeDynamicsScore),
            RiskLevel             = ScaleScore(fp?.RiskLevelScore),
        };
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    /// <summary>Scales a 0–100 score to 0–1 float. Returns MlMissing when null.</summary>
    private static float ScaleScore(double? score)
        => score.HasValue ? Math.Clamp((float)(score.Value / 100.0), 0f, 1f) : MlMissing.Value;

    /// <summary>OLS slope clipped to ±ScoreTrendClip, then rescaled to [-1, 1], shifted to [0, 1].</summary>
    private static float ScaleTrend(double? slope)
    {
        if (!slope.HasValue) return MlMissing.Value;
        var clipped = Math.Clamp((float)slope.Value, -ScoreTrendClip, ScoreTrendClip);
        return (clipped / ScoreTrendClip + 1f) / 2f; // maps [-1,1] → [0,1]
    }

    /// <summary>
    /// Clips <paramref name="v"/> to [<paramref name="min"/>, <paramref name="max"/>] then
    /// linearly rescales to [0, 1]. <paramref name="baseMin"/> defaults to 0 when not supplied.
    /// </summary>
    private static float ClipScale(float v, float min, float max, float? baseMin = null)
    {
        var lo = baseMin ?? 0f;
        var clipped = Math.Clamp(v, min, max);
        return (max - min) == 0f ? 0f : (clipped - lo) / (max - lo);
    }

    private static float ScaleRingCoverage(RingScoreResult ring)
    {
        var all = ring.RingDimensions;
        if (all.Count == 0) return MlMissing.Value;
        return (float)all.Count(d => d.Score.HasValue) / all.Count;
    }
}
