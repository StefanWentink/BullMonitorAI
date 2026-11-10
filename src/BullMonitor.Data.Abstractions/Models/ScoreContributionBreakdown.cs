namespace BullMonitor.Data.Abstractions.Models;

/// <summary>
/// Breakdown of how different ML model contributors influenced a stock's overall score.
/// Provides transparency into which models participated, their weights, and reasoning.
/// </summary>
public sealed class ScoreContributionBreakdown
{
    /// <summary>
    /// List of contributor details, one per active model or model group.
    /// Ordered by descending weight (most influential first).
    /// </summary>
    public List<ContributorDetail> Contributors { get; init; } = [];

    /// <summary>
    /// Metadata note about proxy implementations and roadmap to faithful versions.
    /// E.g., "Idea 5 & 3 active as proxies. See docs for faithful implementations."
    /// </summary>
    public string? IdeasNote { get; init; }
}

/// <summary>
/// Details about a single contributor's participation in the score.
/// Includes load status, weight, actual score contribution, and reasoning.
/// </summary>
public sealed class ContributorDetail
{
    /// <summary>
    /// Human-readable contributor name (e.g., "DefensiveOverlay", "ConsensusMomentum").
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Weight of this contributor in the overall score blend (0.0-1.0).
    /// Example: 0.02 for defensive overlay, 0.05 for consensus momentum.
    /// </summary>
    public double Weight { get; init; }

    /// <summary>
    /// The raw score (0-100) returned by this contributor, before weighting.
    /// Null if contributor returned null (insufficient data, model unavailable).
    /// </summary>
    public double? ContributedScore { get; init; }

    /// <summary>
    /// Whether the model successfully loaded and participated in scoring.
    /// False if model file missing, AUC below threshold, or dependencies unavailable.
    /// </summary>
    public bool IsLoaded { get; init; }

    /// <summary>
    /// Whether this contributor was applicable for this stock.
    /// True for models that fire only on certain price ranges (e.g., Penny models for <$20).
    /// </summary>
    public bool IsApplicable { get; init; } = true;

    /// <summary>
    /// Human-readable explanation of why this contributor fired, gated, or was skipped.
    /// Examples:
    ///   - "Short interest 2.1%, below 10% gate threshold (safe)"
    ///   - "Stock price $45 is outside $1-20 penny range"
    ///   - "Insider sentiment strong: +0.42 (6-week trend accelerating)"
    /// </summary>
    public string? Reason { get; init; }

    /// <summary>
    /// List of underlying model names that compose this contributor ensemble.
    /// For single-model contributors, this list has one entry.
    /// For ensemble contributors, all participating models are listed.
    /// Examples:
    ///   - ["idea5_short_filter_28d"] (single-model gate)
    ///   - ["consensus_momentum_14d_22pct", "consensus_momentum_28d_22pct", "idea3_insider_trend_28d"] (ensemble)
    /// </summary>
    public List<string> SubModels { get; init; } = [];

    /// <summary>
    /// Category name for grouping in UI (e.g., "Analyst Consensus", "Insider Activity", "Defensive Gate").
    /// Used for visual grouping and filtering.
    /// </summary>
    public string? Category { get; init; }

    /// <summary>
    /// Icon/emoji for compact visual representation in UI.
    /// Examples: "📊", "🛡️", "💡", "🚀", "💰", "🔮"
    /// </summary>
    public string? IconEmoji { get; init; }

    /// <summary>
    /// Whether this contributor is a proxy implementation pending faithful version.
    /// True for Idea 5 (DaysToCover proxy) and Idea 3 (30D/14D sentiment proxy).
    /// </summary>
    public bool IsProxyImplementation { get; init; }

    /// <summary>
    /// Roadmap item describing the faithful implementation phase.
    /// Examples: "E-3X-Idea5-Implementation", "E-3X-Idea3-FaithfulRetest"
    /// </summary>
    public string? FaithfulImplementationBacklogItem { get; init; }
}
