namespace BullMonitor.Data.Analysis.Models;

/// <summary>
/// Output of the Factor Ring engine (<c>FactorRingEngine.Compute</c>).
/// Carries the 8 ring nodes, the two primary scores (Foundation + Opportunity),
/// the blended ConvictionScore, an adjusted ConvictionScore with episodic modifiers,
/// and metadata about forward signal convergence.
/// </summary>
public record RingScoreResult
{
    /// <summary>
    /// All scored ring nodes: 4 pillars + 4 bridges + OverallRingScore.
    /// Does not include ForwardMomentumScore (accessed separately).
    /// </summary>
    public IReadOnlyList<ScoreDimension> RingDimensions { get; init; } = [];

    /// <summary>Scored ring nodes that belong to the Foundation ring (Quality, CompoundingQuality, Growth).</summary>
    public IReadOnlyList<ScoreDimension> FoundationDimensions { get; init; } = [];

    /// <summary>Scored ring nodes that belong to the Opportunity ring (Momentum, SmartMoney, Conviction, EstimateEngine, ValueCatalyst, ForwardMomentum).</summary>
    public IReadOnlyList<ScoreDimension> OpportunityDimensions { get; init; } = [];

    /// <summary>Weighted composite of all 8 ring nodes (pillars 2.0, bridges 1.25).</summary>
    public ScoreDimension? OverallRingScore { get; init; }

    /// <summary>
    /// Foundation Score (0–100): business quality floor.
    /// Weighted blend: Quality (40%), CompoundingQuality (25%), Growth (35%).
    /// Changes slowly over weeks/months.
    /// </summary>
    public double? FoundationScore { get; init; }

    /// <summary>
    /// Opportunity Score (0–100): "is NOW the right moment?"
    /// Weighted blend: Momentum (20%), SmartMoney (15%), Conviction (20%),
    /// EstimateEngine (15%), ValueCatalyst (10%), ForwardMomentum (20%).
    /// Changes daily.
    /// </summary>
    public double? OpportunityScore { get; init; }

    /// <summary>
    /// 7 change-signal composite: ForwardMomentumScore — "which stocks are developing into winners?"
    /// Includes convergence premium when ≥4 signals are active and raw &gt; 50.
    /// </summary>
    public ScoreDimension? ForwardMomentumScore { get; init; }

    /// <summary>
    /// Blended Q1 answer: <c>Foundation × 0.40 + Opportunity × 0.60</c>.
    /// Falls back to FoundationScore alone when OpportunityScore is null.
    /// </summary>
    public double? ConvictionScore { get; init; }

    /// <summary>
    /// ConvictionScore after applying episodic <see cref="ConvictionModifiers"/>.
    /// This is the sort key for the Command Centre card list.
    /// Clamped to [0, 100].
    /// </summary>
    public double? AdjustedConvictionScore { get; init; }

    /// <summary>
    /// Episodic bonus/penalty signals (squeeze setups, earnings risk, insider clusters, etc.).
    /// Applied to ConvictionScore for the Command Centre display only — Foundation and
    /// Opportunity scores are unaffected.
    /// </summary>
    public IReadOnlyList<ConvictionModifier> ConvictionModifiers { get; init; } = [];

    /// <summary>Count of ForwardMomentumScore leaves that produced a non-null score (0–10).</summary>
    public int ActiveForwardSignals { get; init; }

    /// <summary>True when the convergence premium (×1.08) was applied to ForwardMomentumScore.</summary>
    public bool ConvergencePremiumApplied { get; init; }

    /// <summary>
    /// Four-pillar architecture result — runs in parallel with the ring engine (Phase 1).
    /// Foundation (business quality), Trajectory (recognition building), Timing (fresh edges), Environment (market structure).
    /// ConvictionScore computed via multiplicative formula: Trajectory × EnvironmentMultiplier × TimingBoost × FoundationFloor.
    /// Design spec: <c>.github/docs/FOUR_PILLAR_ARCHITECTURE.md</c>
    /// </summary>
    public FourPillarResult? FourPillar { get; init; }
}
