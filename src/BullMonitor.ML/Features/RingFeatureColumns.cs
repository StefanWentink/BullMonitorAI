using BullMonitor.ML.Data;

namespace BullMonitor.ML.Features;

/// <summary>
/// Named feature-column subsets for the ring-outcome model.
/// Mirrors the role of <see cref="FeatureColumns"/> but targets <see cref="MlRingFeatureVector"/>.
/// </summary>
public static class RingFeatureColumns
{
    /// <summary>All 39 ring-outcome feature columns.</summary>
    public static readonly string[] All =
    [
        nameof(MlRingFeatureVector.ConvictionScore),
        nameof(MlRingFeatureVector.OverallRingScore),
        nameof(MlRingFeatureVector.MomentumPillar),
        nameof(MlRingFeatureVector.ConvictionPillar),
        nameof(MlRingFeatureVector.GrowthPillar),
        nameof(MlRingFeatureVector.QualityPillar),
        nameof(MlRingFeatureVector.SmartMoneyBridge),
        nameof(MlRingFeatureVector.EstimateEngineBridge),
        nameof(MlRingFeatureVector.CompoundingQualityBridge),
        nameof(MlRingFeatureVector.ValueCatalystBridge),
        nameof(MlRingFeatureVector.ForwardMomentumScore),
        nameof(MlRingFeatureVector.RingCoverage),
        nameof(MlRingFeatureVector.ActiveForwardSignalsFraction),
        nameof(MlRingFeatureVector.ScoreTrend),
        nameof(MlRingFeatureVector.RsRating),
        nameof(MlRingFeatureVector.Rsi14),
        nameof(MlRingFeatureVector.ShortFloat),
        nameof(MlRingFeatureVector.InstitutionalOwnership),
        nameof(MlRingFeatureVector.FcfMargin),
        nameof(MlRingFeatureVector.RoeTtm),
        // Four-pillar main scores
        nameof(MlRingFeatureVector.FourPillarFoundation),
        nameof(MlRingFeatureVector.FourPillarTrajectory),
        nameof(MlRingFeatureVector.FourPillarTiming),
        nameof(MlRingFeatureVector.FourPillarEnvironment),
        nameof(MlRingFeatureVector.FourPillarConviction),
        // Foundation sub-pillars
        nameof(MlRingFeatureVector.Profitability),
        nameof(MlRingFeatureVector.FinancialHealth),
        nameof(MlRingFeatureVector.CompetitivePosition),
        nameof(MlRingFeatureVector.QuarterlyMomentum),
        // Trajectory sub-pillars
        nameof(MlRingFeatureVector.EstimateRevisions),
        nameof(MlRingFeatureVector.EarningsProof),
        nameof(MlRingFeatureVector.InstitutionalRecognition),
        nameof(MlRingFeatureVector.SmartMoneyPositioning),
        // Timing sub-pillars
        nameof(MlRingFeatureVector.FreshCatalysts),
        nameof(MlRingFeatureVector.SentimentShift),
        nameof(MlRingFeatureVector.PriceLagDetection),
        // Environment sub-pillars
        nameof(MlRingFeatureVector.TrendHealth),
        nameof(MlRingFeatureVector.VolumeDynamics),
        nameof(MlRingFeatureVector.RiskLevel),
    ];
}
