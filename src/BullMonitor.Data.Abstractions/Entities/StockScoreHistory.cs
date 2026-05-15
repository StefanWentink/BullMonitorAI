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

    // ── V2 Pillar Architecture ─────────────────────────────────────────────────

    /// <summary>Foundation (0–100): Business quality floor — profitability, health, competitive position, quarterly trends.</summary>
    public double? FoundationScore { get; set; }

    /// <summary>Current Signal (0–100): Fresh actionable signals — analyst momentum, earnings events, smart money, sentiment.</summary>
    public double? CurrentSignalScore { get; set; }

    /// <summary>Signal Momentum (0–100): Rate of change in signals — acceleration, deceleration, convergence.</summary>
    public double? SignalMomentumScore { get; set; }

    /// <summary>Relative Positioning (0–100): Cross-sectional rank vs. peers — sector, industry, market-wide.</summary>
    public double? RelativePositioningScore { get; set; }

    /// <summary>Gate-adjusted final score — primary ranking value.</summary>
    public double? FinalScore { get; set; }

    // ── Per-Pillar Breakdown (JSON dimension trees) ──────────────────────────

    /// <summary>JSON-serialized Foundation dimension tree (sub-pillars → leaves). Null for pre-dimension rows.</summary>
    public string? FoundationBreakdown { get; set; }

    /// <summary>JSON-serialized Current Signal dimension tree. Null for pre-dimension rows.</summary>
    public string? CurrentSignalBreakdown { get; set; }

    /// <summary>JSON-serialized Signal Momentum dimension tree. Null for pre-dimension rows.</summary>
    public string? SignalMomentumBreakdown { get; set; }

    /// <summary>JSON-serialized Relative Positioning dimension tree. Null for pre-dimension rows.</summary>
    public string? RelativePositioningBreakdown { get; set; }

    // ── Velocities (computed from prior snapshots) ───────────────────────────

    /// <summary>Foundation velocity: 93-day OLS slope (points/day).</summary>
    public double? FoundationVelocity { get; set; }

    /// <summary>Current Signal velocity: 28-day OLS slope (points/day).</summary>
    public double? CurrentSignalVelocity { get; set; }

    /// <summary>Signal Momentum velocity: 7-day OLS slope (points/day).</summary>
    public double? SignalMomentumVelocity { get; set; }

    /// <summary>Relative Positioning velocity: 14-day OLS slope (points/day).</summary>
    public double? RelativePositioningVelocity { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation
    public Stock Stock { get; set; } = null!;
}
