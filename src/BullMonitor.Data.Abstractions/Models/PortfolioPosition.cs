using BullMonitor.Data.Abstractions.Enums;

namespace BullMonitor.Data.Abstractions.Models;

/// <summary>
/// Snapshot of a single held portfolio position enriched with thesis-integrity signals.
/// Answers Q2: "Has the reason I bought this stock materially changed?"
/// </summary>
public record PortfolioPosition
{
    public required int StockId { get; init; }
    public required string Symbol { get; init; }
    public required string Name { get; init; }

    // ── Entry context ────────────────────────────────────────────────────────────
    public DateOnly EntryDate { get; init; }
    public decimal EntryPrice { get; init; }

    /// <summary>OverallScore at time of entry (from StockScoreHistory on EntryDate). Null when history predates the snapshot service.</summary>
    public double? EntryOverallScore { get; init; }

    /// <summary>Universe rank at time of entry. Null when history predates the snapshot service.</summary>
    public int? EntryRank { get; init; }

    // ── Current state ────────────────────────────────────────────────────────────
    public double? CurrentScore { get; init; }
    public int? CurrentRank { get; init; }

    /// <summary>Fraction of scoring leaves with data (0–1).</summary>
    public double DataCoverage { get; init; }

    // ── Deltas ───────────────────────────────────────────────────────────────────
    /// <summary>CurrentScore − EntryScore. Negative = deterioration.</summary>
    public double? ScoreDelta { get; init; }

    /// <summary>CurrentRank − EntryRank. Positive = worsened (higher rank number = worse).</summary>
    public int? RankDelta { get; init; }

    /// <summary>OLS slope of OverallScore over the last 20 trading days (pts/day).</summary>
    public double? ScoreTrend { get; init; }

    /// <summary>"Rising" / "Stable" / "Falling" / "Insufficient data".</summary>
    public string ScoreMomentum { get; init; } = "Insufficient data";

    /// <summary>OverallScore delta vs. the closest snapshot on or before 7 days ago.</summary>
    public double? ScoreVelocity7d { get; init; }

    /// <summary>OverallScore delta vs. the closest snapshot on or before 28 days ago.</summary>
    public double? ScoreVelocity28d { get; init; }

    /// <summary>(CurrentPrice − EntryPrice) / EntryPrice. Null when either price is missing.</summary>
    public double? PriceReturnSinceEntry { get; init; }

    // ── Factor Ring pillar breakdown ─────────────────────────────────────────────
    public double? MomentumScore { get; init; }
    public double? ConvictionScore { get; init; }
    public double? GrowthScore { get; init; }
    public double? QualityScore { get; init; }

    // ── Thesis status ────────────────────────────────────────────────────────────
    public ThesisStatus ThesisStatus { get; init; }
    public IReadOnlyList<string> ExitSignals { get; init; } = [];
    public IReadOnlyList<string> WatchSignals { get; init; } = [];

    // ── Score anomaly ────────────────────────────────────────────────────────────
    /// <summary>
    /// SrCnn anomaly score for this position's score history (0–100).
    /// High score = stock is behaving unlike its own historical pattern.
    /// Null when insufficient score history exists (fewer than 30 days).
    /// </summary>
    public double? AnomalyScore { get; init; }

    // ── Replacement ──────────────────────────────────────────────────────────────
    /// <summary>Top replacement candidate when ThesisStatus == Exit. Null otherwise.</summary>
    public ReplacementCandidate? TopReplacement { get; init; }
}
