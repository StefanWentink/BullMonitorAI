namespace BullMonitor.Data.Abstractions.Models;

/// <summary>
/// An actionable portfolio decision: a position that needs attention (Watch or Exit)
/// paired with its top replacement candidate when the status is Exit.
/// </summary>
public record PortfolioAction
{
    public required PortfolioPosition Position { get; init; }

    /// <summary>Replacement candidate — populated for Exit positions, null for Watch-only.</summary>
    public required ReplacementCandidate? Replacement { get; init; }

    /// <summary>"Consider selling" (Exit) or "Watch closely" (Watch).</summary>
    public required string ActionLabel { get; init; }

    /// <summary>The single most compelling reason to act.</summary>
    public required string PrimaryReason { get; init; }

    /// <summary>0–100. Exit scores higher than Watch; within each group higher = more urgent.</summary>
    public int UrgencyScore { get; init; }
}
