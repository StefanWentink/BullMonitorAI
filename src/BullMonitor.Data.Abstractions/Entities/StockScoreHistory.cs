namespace BullMonitor.Data.Abstractions.Entities;

/// <summary>
/// Daily per-stock scoring snapshot — one row per stock per calendar day.
/// Unique on <c>(StockId, SnapshotDate)</c>.
/// Written by <see cref="BullMonitor.Data.Analysis.Services.StockScoreSnapshotService"/>
/// for both live daily snapshots and historical backfill.
/// </summary>
public class StockScoreHistory
{
    public long Id { get; set; }
    public int StockId { get; set; }

    /// <summary>UTC calendar date on which this snapshot was taken.</summary>
    public DateOnly SnapshotDate { get; set; }

    // ── Scores ────────────────────────────────────────────────────────────────

    public double? OverallScore { get; set; }
    public double? MomentumScore { get; set; }
    public double? FundamentalScore { get; set; }
    public double? GrowthScore { get; set; }

    /// <summary>Foundation Score (business quality floor). Ring engine only.</summary>
    public double? FoundationScore { get; set; }

    /// <summary>Opportunity Score (is now the right moment?). Ring engine only.</summary>
    public double? OpportunityScore { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation
    public Stock Stock { get; set; } = null!;
}
