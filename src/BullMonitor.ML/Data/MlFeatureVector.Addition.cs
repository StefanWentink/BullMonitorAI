// Additions to MlFeatureVector.cs (columns 96–99)
// This file documents the 4 new features added to improve F1 scores in imbalanced models
// 
// These should be added to MlFeatureVector.cs before the "Meta / training-only columns" section
// at lines 318–319:

namespace BullMonitor.ML.Data.FeatureAdditions;

/// <summary>
/// Four new feature columns added to MlFeatureVector for improved signal quality.
/// Insertion point: after BullishConfluenceCount [LoadColumn(95)], before SampleWeight.
/// 
/// This improves F1 scores for models with < 5% positive rate by providing:
/// 1. Volatility context (for riskier setups)
/// 2. Sector regime context (for market-relative alpha)
/// 3. Enhanced insider sentiment (for conviction blending)
/// 4. Market volatility baseline (for confluence detection)
/// </summary>
public static class MlFeatureVectorAdditions
{
    /// <summary>
    /// LoadColumn 96: Average True Range as % of price (VolatileAtr).
    /// Higher = elevated volatility; often missing for pennies (use MlMissing.Value -1f).
    /// </summary>
    public const byte VolatileAtrColumn = 96;

    /// <summary>
    /// LoadColumn 97: ATR % change vs 20D average (VolatilitySpike).
    /// Positive = volatility expanding; negative = compressing.
    /// </summary>
    public const byte VolatilitySpikeColumn = 97;

    /// <summary>
    /// LoadColumn 98: Sector ETF 28-day absolute return (SectorMomentum28D).
    /// Provides regime context independent of stock performance.
    /// Helps distinguish sector-wide moves from stock-specific outperformance.
    /// </summary>
    public const byte SectorMomentum28DColumn = 98;

    /// <summary>
    /// LoadColumn 99: Net insider sentiment 30D (NetInsiderSentiment30DExtended).
    /// More sensitive than 90D; captures current insider positioning.
    /// Positive = net buying; negative = net selling.
    /// </summary>
    public const byte NetInsiderSentiment30DExtendedColumn = 99;
}
