namespace BullMonitor.Data.Analysis.Models;

/// <summary>
/// Output of the Factor Ring engine (<c>FactorRingEngine.Compute</c>).
/// Carries the 8 ring nodes, the two independent scores, the blended ConvictionScore
/// and metadata about forward signal convergence.
/// </summary>
public record RingScoreResult
{
    /// <summary>
    /// All scored ring nodes: 4 pillars (Momentum, Conviction, Growth, Quality) +
    /// 4 bridges (Smart Money, Estimate Engine, Compounding Quality, Value Catalyst) +
    /// the OverallRingScore node. Does not include ForwardMomentumScore.
    /// </summary>
    public IReadOnlyList<ScoreDimension> RingDimensions { get; init; } = [];

    /// <summary>
    /// Weighted composite of all 8 ring nodes (pillars weight 2.0, bridges weight 1.25).
    /// Represents cross-sectional quality: "how good is this stock right now?"
    /// Null when no ring node has sufficient data.
    /// </summary>
    public ScoreDimension? OverallRingScore { get; init; }

    /// <summary>
    /// 7 change-signal composite: "which stocks are developing into winners?"
    /// Includes convergence premium when ≥4 signals are active and raw > 50.
    /// Null when fewer than 1 leaf has data.
    /// </summary>
    public ScoreDimension? ForwardMomentumScore { get; init; }

    /// <summary>
    /// Blended Q1 answer: <c>OverallRingScore × 0.40 + ForwardMomentumScore × 0.60</c>.
    /// Falls back to OverallRingScore alone when ForwardMomentumScore is null.
    /// Null when both are null.
    /// </summary>
    public double? ConvictionScore { get; init; }

    /// <summary>
    /// Count of ForwardMomentumScore leaves that produced a non-null score (0–7).
    /// Frontend displays "N/7 signals active".
    /// </summary>
    public int ActiveForwardSignals { get; init; }

    /// <summary>
    /// True when the convergence premium (×1.08) was applied to ForwardMomentumScore
    /// because ≥4 change signals were active and the raw score exceeded 50.
    /// </summary>
    public bool ConvergencePremiumApplied { get; init; }
}
