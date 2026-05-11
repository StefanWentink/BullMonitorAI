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

    // ── Four-Pillar Architecture (Phase 2+) ──────────────────────────────────

    /// <summary>
    /// Foundation (0–100): Business quality floor — profitability, health, competitive position, quarterly trends.
    /// Changes quarterly. 80+ = fortress, 60-79 = quality compounder, 40-59 = average, 20-39 = cyclical, &lt;20 = distressed.
    /// </summary>
    public double? FoundationScore { get; set; }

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

    // ── Per-Pillar Breakdown (JSON dimension trees) ──────────────────────────

    /// <summary>JSON-serialized Foundation dimension tree (sub-pillars → leaves). Null for pre-dimension rows.</summary>
    public string? FoundationBreakdown { get; set; }

    /// <summary>JSON-serialized Trajectory dimension tree (sub-pillars → leaves). Null for pre-dimension rows.</summary>
    public string? TrajectoryBreakdown { get; set; }

    /// <summary>JSON-serialized Timing dimension tree (sub-pillars → leaves). Null for pre-dimension rows.</summary>
    public string? TimingBreakdown { get; set; }

    /// <summary>JSON-serialized Environment dimension tree (sub-pillars → leaves). Null for pre-dimension rows.</summary>
    public string? EnvironmentBreakdown { get; set; }

    // ── Velocities (Phase 3 — computed from prior snapshots) ─────────────────

    /// <summary>Foundation velocity: 93-day OLS slope (points/day). Positive = improving quality (~1 quarter window).</summary>
    public double? FoundationVelocity { get; set; }

    /// <summary>Trajectory velocity: 28-day OLS slope (points/day). Positive = recognition building (~4 week window).</summary>
    public double? TrajectoryVelocity { get; set; }

    /// <summary>Timing velocity: 7-day OLS slope (points/day). Positive = fresh edges appearing (~1 week window).</summary>
    public double? TimingVelocity { get; set; }

    /// <summary>Environment velocity: 14-day OLS slope (points/day). Negative = market structure deteriorating (~2 week window).</summary>
    public double? EnvironmentVelocity { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation
    public Stock Stock { get; set; } = null!;
}
