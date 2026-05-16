using BullMonitor.Data.Analysis.Services.V2;

namespace BullMonitor.Data.Analysis.Models;

/// <summary>
/// Dynamic pillar scoring result — carries N pillars as <see cref="ScoreDimension"/> trees
/// plus a gate-adjusted final score. Frontend loops <see cref="Pillars"/> dynamically.
/// </summary>
public record FourPillarResult
{
    /// <summary>All pillar dimensions ordered by <see cref="ScoreDimension.Order"/>. Frontend iterates this.</summary>
    public IReadOnlyList<ScoreDimension> Pillars { get; init; } = [];

    /// <summary>Weighted average of pillar scores before gate adjustments (0–100).</summary>
    public double? RawScore { get; init; }

    /// <summary>Gate-adjusted final score — primary ranking value.</summary>
    public double? ConvictionScore { get; init; }

    // ── Convenience accessors (by pillar order for backend code that needs a specific pillar) ──

    /// <summary>Foundation pillar score (index 0). Null when unavailable.</summary>
    public double? FoundationScore => Pillars.Count > 0 ? Pillars[0].Score : null;

    /// <summary>Current Signal pillar score (index 1). Null when unavailable.</summary>
    public double? CurrentSignalScore => Pillars.Count > 1 ? Pillars[1].Score : null;

    /// <summary>Signal Momentum pillar score (index 2). Null when unavailable.</summary>
    public double? SignalMomentumScore => Pillars.Count > 2 ? Pillars[2].Score : null;

    /// <summary>Relative Positioning pillar score (index 3). Null when unavailable.</summary>
    public double? RelativePositioningScore => Pillars.Count > 3 ? Pillars[3].Score : null;

    // ── Gate multipliers (informational) ──────────────────────────────────────────

    public double FoundationGateMultiplier { get; init; } = 1.0;
    public double ConfluenceMultiplier { get; init; } = 1.0;
    public double RiskDampeningMultiplier { get; init; } = 1.0;
    public double CoherenceMultiplier { get; init; } = 1.0;
    public double EarningsProximityMultiplier { get; init; } = 1.0;
    public double PtPurityMultiplier { get; init; } = 1.0;
    public double MomentumExhaustionMultiplier { get; init; } = 1.0;
    public bool ConflictFlagged { get; init; }

    /// <summary>Creates a <see cref="FourPillarResult"/> from a v2 <see cref="ScoringResult"/>.</summary>
    public static FourPillarResult FromScoringResult(ScoringResult result) => new()
    {
        Pillars = result.AllDimensions,
        RawScore = result.RawScore,
        ConvictionScore = result.FinalScore,
        FoundationGateMultiplier = result.FoundationGateMultiplier,
        ConfluenceMultiplier = result.ConfluenceMultiplier,
        RiskDampeningMultiplier = result.RiskDampeningMultiplier,
        CoherenceMultiplier = result.CoherenceMultiplier,
        EarningsProximityMultiplier = result.EarningsProximityMultiplier,
        PtPurityMultiplier = result.PtPurityMultiplier,
        MomentumExhaustionMultiplier = result.MomentumExhaustionMultiplier,
        ConflictFlagged = result.ConflictFlagged,
    };

    /// <summary>
    /// Returns a slim copy with SubScores stripped from each pillar.
    /// Used for summary/list endpoints to reduce JSON payload size.
    /// </summary>
    public FourPillarResult ToSummary() => this with
    {
        Pillars = Pillars.Select(p => p with { SubScores = [] }).ToList(),
    };
}
