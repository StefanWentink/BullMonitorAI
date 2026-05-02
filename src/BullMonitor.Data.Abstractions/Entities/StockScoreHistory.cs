namespace BullMonitor.Data.Abstractions.Entities;

/// <summary>
/// Daily per-stock scoring snapshot — one row per stock per calendar day.
/// Unique on <c>(StockId, SnapshotDate)</c>.
/// <para>
/// Legacy columns (<c>FundamentalScore</c>, <c>CompounderScore</c>, <c>CatalystScore</c>,
/// <c>MomentumProfileScore</c>) are retained for backward compatibility and velocity deltas
/// computed against existing history rows.
/// Ring columns (<c>ConvictionScore</c>, <c>QualityScore</c>, bridge scores, <c>Rank</c>,
/// <c>UniverseSize</c>, <c>DataCoverage</c>) are populated by
/// <see cref="BullMonitor.Data.Analysis.Services.StockScoreSnapshotService"/>
/// when <c>UseRingEngine = true</c>.
/// </para>
/// </summary>
public class StockScoreHistory
{
    public long Id { get; set; }
    public int StockId { get; set; }

    /// <summary>UTC calendar date on which this snapshot was taken.</summary>
    public DateOnly SnapshotDate { get; set; }

    // ── Legacy engine scores ───────────────────────────────────────────────────

    public double? OverallScore { get; set; }
    public double? MomentumScore { get; set; }
    public double? FundamentalScore { get; set; }
    public double? GrowthScore { get; set; }

    /// <summary>Quality + growth composite (legacy CompounderProfile).</summary>
    public double? CompounderScore { get; set; }

    /// <summary>Catalyst composite (legacy CatalystProfile).</summary>
    public double? CatalystScore { get; set; }

    /// <summary>Momentum-profile composite (legacy MomentumProfile).</summary>
    public double? MomentumProfileScore { get; set; }

    // ── Factor Ring pillar scores (Phase 2+) ───────────────────────────────────

    /// <summary>Conviction pillar score from the Factor Ring engine (0–100). Null before Phase 3 integration.</summary>
    public double? ConvictionScore { get; set; }

    /// <summary>Quality pillar score from the Factor Ring engine (0–100). Null before Phase 3 integration.</summary>
    public double? QualityScore { get; set; }

    // ── Factor Ring bridge scores ──────────────────────────────────────────────

    /// <summary>Smart Money bridge score (0–100). Null before Phase 3 integration.</summary>
    public double? SmartMoneyScore { get; set; }

    /// <summary>Estimate Engine bridge score (0–100). Null before Phase 3 integration.</summary>
    public double? EstimateEngineScore { get; set; }

    /// <summary>Compounding Quality bridge score (0–100). Null before Phase 3 integration.</summary>
    public double? CompoundingQualityScore { get; set; }

    /// <summary>Value Catalyst bridge score (0–100). Null before Phase 3 integration.</summary>
    public double? ValueCatalystScore { get; set; }

    // ── Universe ranking ────────────────────────────────────────────────────────

    /// <summary>Fraction of data points available (0–1). Null before Phase 3 integration.</summary>
    public double? DataCoverage { get; set; }

    /// <summary>Ordinal rank in the active-stock universe on this date (1 = best). Null during startup period (&lt;10 stocks).</summary>
    public int? Rank { get; set; }

    /// <summary>Total number of scored stocks on this date. Used to normalise rank comparisons.</summary>
    public int? UniverseSize { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation
    public Stock Stock { get; set; } = null!;
}
