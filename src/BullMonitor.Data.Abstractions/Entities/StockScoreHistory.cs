using System;

namespace BullMonitor.Data.Abstractions.Entities;

/// <summary>
/// Daily per-stock scoring snapshot — one row per stock per calendar day.
/// Unique on <c>(StockId, SnapshotDate)</c>.
/// Written by <see cref="BullMonitor.Data.Analysis.Services.StockScoreSnapshotService"/>
/// for both live daily snapshots and historical backfill.
/// <para>
/// Schema migrated to four-pillar architecture (Phase 2). Old fields marked obsolete but retained for backward compatibility.
/// Design spec: <c>.github/docs/FOUR_PILLAR_ARCHITECTURE.md</c>
/// </para>
/// </summary>
public class StockScoreHistory
{
    public long Id { get; set; }
    public int StockId { get; set; }

    /// <summary>UTC calendar date on which this snapshot was taken.</summary>
    public DateOnly SnapshotDate { get; set; }

    // ── Legacy Scores (Obsolete, Phase 1 compatibility) ──────────────────────

    [Obsolete("Use ConvictionScore from four-pillar architecture instead. Will be removed in future version.")]
    public double? OverallScore { get; set; }

    [Obsolete("Use EnvironmentScore (TrendHealth sub-pillar) from four-pillar architecture instead. Will be removed in future version.")]
    public double? MomentumScore { get; set; }

    [Obsolete("Use FoundationScore (Profitability + FinancialHealth sub-pillars) from four-pillar architecture instead. Will be removed in future version.")]
    public double? FundamentalScore { get; set; }

    [Obsolete("Use TrajectoryScore (EarningsProof sub-pillar) from four-pillar architecture instead. Will be removed in future version.")]
    public double? GrowthScore { get; set; }

    [Obsolete("Use new FoundationScore from four-pillar architecture (4 sub-pillars: Profitability, FinancialHealth, CompetitivePosition, QuarterlyMomentum). Will be removed in future version.")]
    public double? FoundationScore { get; set; }

    [Obsolete("Use new TrajectoryScore + TimingScore from four-pillar architecture instead. Will be removed in future version.")]
    public double? OpportunityScore { get; set; }

    // ── Four-Pillar Architecture (Phase 2+) ──────────────────────────────────

    /// <summary>
    /// Foundation (0–100): Business quality floor — profitability, health, competitive position, quarterly trends.
    /// Changes quarterly. 80+ = fortress, 60-79 = quality compounder, 40-59 = average, 20-39 = cyclical, &lt;20 = distressed.
    /// </summary>
    public double? FourPillarFoundationScore { get; set; }

    /// <summary>
    /// Trajectory (0–100): Recognition of improvement — estimate revisions, earnings proof, institutional accumulation, smart money.
    /// Alpha engine. 80+ = strong recognition, 60-79 = building momentum, 40-59 = neutral, 20-39 = losing recognition, &lt;20 = negative cycle.
    /// </summary>
    public double? TrajectoryScore { get; set; }

    /// <summary>
    /// Timing (0–100): Fresh unpriced catalysts — PT bursts, insider buys, sentiment shift, price lag.
    /// Days window. 80+ = strong edge, 60-79 = moderate edge, 40-59 = no edge, 20-39 = fading, &lt;20 = negative.
    /// </summary>
    public double? TimingScore { get; set; }

    /// <summary>
    /// Environment (0–100): Market structure support — trend health, volume dynamics, risk level.
    /// Veto power. 80+ = tailwind, 60-79 = supportive, 40-59 = neutral, 20-39 = headwind, &lt;20 = hostile (DAVE detector).
    /// </summary>
    public double? EnvironmentScore { get; set; }

    /// <summary>
    /// ConvictionScore (0–120+): Multiplicative blend = Trajectory × EnvironmentMultiplier × TimingBoost × FoundationFloor.
    /// Primary ranking score. Replaces OverallScore.
    /// </summary>
    public double? ConvictionScore { get; set; }

    // ── Foundation Sub-Pillars (4 × 25%) ─────────────────────────────────────

    /// <summary>Profitability (0–100, 25% of Foundation): Gross margin, net margin, ROE, operating margin.</summary>
    public double? ProfitabilityScore { get; set; }

    /// <summary>Financial Health (0–100, 25% of Foundation): Piotroski, debt trend, current ratio, interest coverage, earnings quality.</summary>
    public double? FinancialHealthScore { get; set; }

    /// <summary>Competitive Position (0–100, 25% of Foundation): Gross margin trend, R&amp;D intensity, SGA leverage, dilution, SBC-adjusted FCF.</summary>
    public double? CompetitivePositionScore { get; set; }

    /// <summary>Quarterly Momentum (0–100, 25% of Foundation): Net margin slope (8Q), FCF trend (8Q), ROE trend (6Q), revenue acceleration (6Q).</summary>
    public double? QuarterlyMomentumScore { get; set; }

    // ── Trajectory Sub-Pillars ───────────────────────────────────────────────

    /// <summary>Estimate Revisions (0–100, 30% of Trajectory): Zacks rank, EPS revision (30d), PT velocity (90d), analyst upside.</summary>
    public double? EstimateRevisionsScore { get; set; }

    /// <summary>Earnings Proof (0–100, 25% of Trajectory): EPS beat streak, revenue beat streak, surprise magnitude, surprise acceleration.</summary>
    public double? EarningsProofScore { get; set; }

    /// <summary>Institutional Recognition (0–100, 25% of Trajectory): Hedge fund accumulation, inst ownership change, investor flow, SmartScore.</summary>
    public double? InstitutionalRecognitionScore { get; set; }

    /// <summary>Smart Money Positioning (0–100, 20% of Trajectory): Best analyst ratio, insider cluster, options flow, short interest trend.</summary>
    public double? SmartMoneyPositioningScore { get; set; }

    // ── Timing Sub-Pillars ───────────────────────────────────────────────────

    /// <summary>Fresh Catalysts (0–100, 40% of Timing): PT burst (14d), insider buy recency, consensus drift (30d), PEAD (&lt;14d).</summary>
    public double? FreshCatalystsScore { get; set; }

    /// <summary>Sentiment Shift (0–100, 30% of Timing): News sentiment, blogger sentiment, SmartScore change (7d), analyst upgrade (&lt;30d).</summary>
    public double? SentimentShiftScore { get; set; }

    /// <summary>Price Lag Detection (0–100, 30% of Timing): PT gap widening, upside expanding, inst buying + flat price, PEAD opportunity.</summary>
    public double? PriceLagDetectionScore { get; set; }

    // ── Environment Sub-Pillars ──────────────────────────────────────────────

    /// <summary>Trend Health (0–100, 40% of Environment): RS Rating, SMA alignment, multi-frame return, 52W high proximity.</summary>
    public double? TrendHealthScore { get; set; }

    /// <summary>Volume Dynamics (0–100, 35% of Environment): Relative volume, distribution days (inverse), short volume trend, accumulation line.</summary>
    public double? VolumeDynamicsScore { get; set; }

    /// <summary>Risk Level (0–100, 25% of Environment): RSI zone, overextension signals (inverse), 52W high exhaustion, volatility regime.</summary>
    public double? RiskLevelScore { get; set; }

    // ── Velocities (Phase 3 — computed from prior snapshots) ─────────────────

    /// <summary>Foundation velocity: 60-day OLS slope (points/day). Positive = improving quality.</summary>
    public double? FoundationVelocity { get; set; }

    /// <summary>Trajectory velocity: 20-day OLS slope (points/day). Positive = recognition building.</summary>
    public double? TrajectoryVelocity { get; set; }

    /// <summary>Timing velocity: 5-day OLS slope (points/day). Positive = fresh edges appearing.</summary>
    public double? TimingVelocity { get; set; }

    /// <summary>Environment velocity: 10-day OLS slope (points/day). Negative = market structure deteriorating (sell signal).</summary>
    public double? EnvironmentVelocity { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation
    public Stock Stock { get; set; } = null!;
}
