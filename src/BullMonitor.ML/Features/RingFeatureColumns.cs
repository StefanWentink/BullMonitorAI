using BullMonitor.ML.Data;

namespace BullMonitor.ML.Features;

/// <summary>
/// Named feature-column subsets for the ring-outcome model.
/// Mirrors the role of <see cref="FeatureColumns"/> but targets <see cref="MlRingFeatureVector"/>.
/// </summary>
public static class RingFeatureColumns
{
    /// <summary>All 20 ring-outcome feature columns.</summary>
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
    ];
}
