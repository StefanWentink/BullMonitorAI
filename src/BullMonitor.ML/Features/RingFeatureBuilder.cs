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
            FourPillarTrajectory  = ScaleScore(fp?.CurrentSignalScore),
            FourPillarTiming      = ScaleScore(fp?.SignalMomentumScore),
            FourPillarEnvironment = ScaleScore(fp?.RelativePositioningScore),
            FourPillarConviction  = fp?.ConvictionScore.HasValue == true
                ? Math.Clamp((float)(fp.ConvictionScore!.Value / 120.0), 0f, 1f)
                : MlMissing.Value,
            // Foundation sub-pillars (look up by name in dimension tree)
            Profitability         = ScaleScore(FindSubScore(fp, "Foundation", "Profitability")),
            FinancialHealth       = ScaleScore(FindSubScore(fp, "Foundation", "FinancialHealth")),
            CompetitivePosition   = ScaleScore(FindSubScore(fp, "Foundation", "CompetitivePosition")),
            QuarterlyMomentum     = ScaleScore(FindSubScore(fp, "Foundation", "QuarterlyMomentum")),
            // Trajectory sub-pillars
            EstimateRevisions     = ScaleScore(FindSubScore(fp, "CurrentSignal", "EstimateRevisions")),
            EarningsProof         = ScaleScore(FindSubScore(fp, "CurrentSignal", "EarningsProof")),
            InstitutionalRecognition = ScaleScore(FindSubScore(fp, "CurrentSignal", "InstitutionalRecognition")),
            SmartMoneyPositioning = ScaleScore(FindSubScore(fp, "CurrentSignal", "SmartMoney")),
            // Timing sub-pillars
            FreshCatalysts        = ScaleScore(FindSubScore(fp, "SignalMomentum", "FreshCatalysts")),
            SentimentShift        = ScaleScore(FindSubScore(fp, "SignalMomentum", "SentimentShift")),
            PriceLagDetection     = ScaleScore(FindSubScore(fp, "SignalMomentum", "PriceLag")),
            // Environment sub-pillars
            TrendHealth           = ScaleScore(FindSubScore(fp, "RelativePositioning", "TrendHealth")),
            VolumeDynamics        = ScaleScore(FindSubScore(fp, "RelativePositioning", "VolumeDynamics")),
            RiskLevel             = ScaleScore(FindSubScore(fp, "RelativePositioning", "RiskLevel")),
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

    private static double? FindSubScore(FourPillarResult? fp, string pillarName, string subName)
    {
        if (fp is null) return null;
        var pillar = fp.Pillars.FirstOrDefault(d => d.Name.Equals(pillarName, StringComparison.OrdinalIgnoreCase));
        return pillar?.SubScores.FirstOrDefault(s => s.Name.Equals(subName, StringComparison.OrdinalIgnoreCase))?.Score;
    }
}
