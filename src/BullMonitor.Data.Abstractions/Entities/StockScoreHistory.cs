namespace BullMonitor.Data.Abstractions.Entities;

/// <summary>
/// Daily per-stock scoring snapshot written by <c>POST /api/analysis/snapshot</c>.
/// Provides the historical baseline for computing <c>ScoreVelocity7d</c> and
/// the <c>IsAccelerating</c> rising-star signal.
/// One row per stock per calendar day (unique on <c>StockId + SnapshotDate</c>).
/// </summary>
public class StockScoreHistory
{
    public long Id { get; set; }
    public int StockId { get; set; }

    /// <summary>UTC calendar date on which this snapshot was taken.</summary>
    public DateOnly SnapshotDate { get; set; }

    public double? OverallScore { get; set; }
    public double? MomentumScore { get; set; }
    public double? FundamentalScore { get; set; }
    public double? GrowthScore { get; set; }

    /// <summary>Quality + growth composite score snapshot for velocity tracking.</summary>
    public double? CompounderScore { get; set; }

    /// <summary>Catalyst composite score snapshot for velocity tracking.</summary>
    public double? CatalystScore { get; set; }

    /// <summary>Momentum-profile composite score snapshot for velocity tracking.</summary>
    public double? MomentumProfileScore { get; set; }

    // Navigation
    public Stock Stock { get; set; } = null!;
}
