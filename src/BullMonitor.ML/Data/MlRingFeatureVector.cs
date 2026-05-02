using Microsoft.ML.Data;

namespace BullMonitor.ML.Data;

/// <summary>
/// Feature vector for the ring-outcome model.
/// Built from the Factor Ring's computed pillar/bridge scores, EDGAR fundamentals,
/// Finviz technicals, and score-velocity — all signals already computed by the ring engine.
///
/// Deliberately separate from <see cref="MlFeatureVector"/> to avoid
/// <c>[LoadColumn]</c> index collisions and to keep the ring model self-contained.
///
/// Missing values use <see cref="MlMissing.Value"/> (-1f) so that FastTree's
/// built-in split-on-missing handling works correctly.
///
/// Feature groups:
///   R  — Factor Ring pillar + bridge scores (normalised 0–100 → 0–1 for ML)
///   V  — ScoreVelocity trend + momentum
///   F  — Finviz technical signals (RSI, short float, institutional ownership)
///   E  — EDGAR fundamental quality signals (FCF margin, ROE, Piotroski)
/// </summary>
public sealed class MlRingFeatureVector
{
    // ── R: Factor Ring scores ────────────────────────────────────────────────
    // All ring scores are scaled 0–100. Stored as float in [0, 1] by dividing by 100
    // so that FastTree treats them consistently with probability-like features.

    /// <summary>Blended conviction score (ring × 0.40 + forward momentum × 0.60). Primary Q1 answer.</summary>
    [LoadColumn(0)] public float ConvictionScore { get; set; }

    /// <summary>Weighted composite of all 8 ring nodes (0–100 scaled to 0–1).</summary>
    [LoadColumn(1)] public float OverallRingScore { get; set; }

    /// <summary>Momentum pillar score (0–100 → 0–1).</summary>
    [LoadColumn(2)] public float MomentumPillar { get; set; }

    /// <summary>Analyst Conviction pillar score (0–100 → 0–1).</summary>
    [LoadColumn(3)] public float ConvictionPillar { get; set; }

    /// <summary>Growth pillar score (0–100 → 0–1).</summary>
    [LoadColumn(4)] public float GrowthPillar { get; set; }

    /// <summary>Quality pillar score (0–100 → 0–1).</summary>
    [LoadColumn(5)] public float QualityPillar { get; set; }

    /// <summary>Smart Money bridge score — hedge-fund + insider signal (0–100 → 0–1).</summary>
    [LoadColumn(6)] public float SmartMoneyBridge { get; set; }

    /// <summary>Estimate Engine bridge score — earnings estimate revision quality (0–100 → 0–1).</summary>
    [LoadColumn(7)] public float EstimateEngineBridge { get; set; }

    /// <summary>Compounding Quality bridge score — FCF quality + earnings consistency (0–100 → 0–1).</summary>
    [LoadColumn(8)] public float CompoundingQualityBridge { get; set; }

    /// <summary>Value Catalyst bridge score — valuation vs. earnings momentum (0–100 → 0–1).</summary>
    [LoadColumn(9)] public float ValueCatalystBridge { get; set; }

    /// <summary>Forward momentum score — 7 change-signal composite (0–100 → 0–1).</summary>
    [LoadColumn(10)] public float ForwardMomentumScore { get; set; }

    /// <summary>Fraction of Factor Ring leaves that returned a non-null score (0–1). Proxy for data coverage.</summary>
    [LoadColumn(11)] public float RingCoverage { get; set; }

    /// <summary>Count of active forward-momentum signals (0–7), normalised to 0–1 by dividing by 7.</summary>
    [LoadColumn(12)] public float ActiveForwardSignalsFraction { get; set; }

    // ── V: ScoreVelocity ─────────────────────────────────────────────────────

    /// <summary>OLS slope of OverallScore over last 20 days (pts/day). Clipped to ±5 and scaled to [-1, 1].</summary>
    [LoadColumn(13)] public float ScoreTrend { get; set; }

    /// <summary>Relative Strength Rating percentile (1–100 → 0–1).</summary>
    [LoadColumn(14)] public float RsRating { get; set; }

    // ── F: Finviz technical signals ──────────────────────────────────────────

    /// <summary>RSI(14) — momentum oscillator (0–100 → 0–1). MlMissing when no Finviz data.</summary>
    [LoadColumn(15)] public float Rsi14 { get; set; }

    /// <summary>Short float % (fraction short / float shares). Clipped to 0–0.50, scaled to 0–1.</summary>
    [LoadColumn(16)] public float ShortFloat { get; set; }

    /// <summary>Institutional ownership fraction (0–1). MlMissing when unavailable.</summary>
    [LoadColumn(17)] public float InstitutionalOwnership { get; set; }

    // ── E: EDGAR fundamental quality ─────────────────────────────────────────

    /// <summary>Free cash flow margin (latest annual). Clipped to [-0.5, 0.5], scaled to [0, 1].</summary>
    [LoadColumn(18)] public float FcfMargin { get; set; }

    /// <summary>Return on equity TTM. Clipped to [-1, 1], scaled to [0, 1].</summary>
    [LoadColumn(19)] public float RoeTtm { get; set; }

    // ── Label ────────────────────────────────────────────────────────────────

    /// <summary>
    /// True when the stock's OverallScore was higher 60 days after the snapshot date.
    /// Assigned during offline training; ignored during inference.
    /// Reuses the same label column name as <see cref="MlFeatureVector.IsTopQuintileRiser28D"/>
    /// so the shared <see cref="MlPrediction"/> class and trainer pipeline work unchanged.
    /// </summary>
    [LoadColumn(20), ColumnName("Label")] public bool IsWinner { get; set; }
}
