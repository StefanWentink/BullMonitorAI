using BullMonitor.Data.Analysis.Models;

namespace BullMonitor.Data.Analysis.Services.V2;

/// <summary>
/// Complete result of a v2 scoring engine run for a single stock.
/// Contains all four pillar scores, conviction gate output, and leaf-level detail.
/// </summary>
public sealed class ScoringResult
{
    // ── Pillar scores (0–100 scale) ──────────────────────────────────────────

    /// <summary>Pillar 1: Foundation — Is this a healthy company worth owning?</summary>
    public double? FoundationScore { get; init; }

    /// <summary>Pillar 2: Current Signal — How attractive is this stock right now?</summary>
    public double? CurrentSignalScore { get; init; }

    /// <summary>Pillar 3: Signal Momentum — Is this stock becoming more or less attractive?</summary>
    public double? SignalMomentumScore { get; init; }

    /// <summary>Pillar 4: Relative Positioning — Is the context favorable?</summary>
    public double? RelativePositioningScore { get; init; }

    // ── Final score ──────────────────────────────────────────────────────────

    /// <summary>Weighted blend of all 4 pillars before conviction gate adjustments.</summary>
    public double? RawScore { get; init; }

    /// <summary>Final score after all conviction gate adjustments (0–100).</summary>
    public double? FinalScore { get; init; }

    // ── Pillar dimensions (leaf-level detail) ────────────────────────────────

    public ScoreDimension? FoundationDimension { get; init; }
    public ScoreDimension? CurrentSignalDimension { get; init; }
    public ScoreDimension? SignalMomentumDimension { get; init; }
    public ScoreDimension? RelativePositioningDimension { get; init; }

    // ── Conviction gate details ──────────────────────────────────────────────

    public double FoundationGateMultiplier { get; init; } = 1.0;
    public double ConfluenceMultiplier { get; init; } = 1.0;
    public double RiskDampeningMultiplier { get; init; } = 1.0;
    public double CoherenceMultiplier { get; init; } = 1.0;
    public double EarningsProximityMultiplier { get; init; } = 1.0;
    public double PtPurityMultiplier { get; init; } = 1.0;
    public double MomentumExhaustionMultiplier { get; init; } = 1.0;
    public bool ConflictFlagged { get; init; }

    /// <summary>All subpillar dimensions flattened for API consumption.</summary>
    public IReadOnlyList<ScoreDimension> AllDimensions { get; init; } = [];
}
