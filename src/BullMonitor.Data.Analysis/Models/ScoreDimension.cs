namespace BullMonitor.Data.Analysis.Models;

/// <summary>
/// A self-describing score node in a two-level tree.
/// Top-level nodes represent major scoring dimensions (e.g. "AnalystConviction", "Momentum").
/// Leaf nodes (<see cref="SubScores"/> is empty) represent the individual weighted signals
/// that were combined to produce the parent's <see cref="Score"/>.
/// </summary>
/// <param name="Name">Stable machine-friendly identifier (e.g. "AnalystConviction", "ZacksRank").</param>
/// <param name="Label">Short human-readable display name (e.g. "Conviction").</param>
/// <param name="Description">Tooltip-length explanation of what this node measures.</param>
/// <param name="Order">Display order within the parent's <see cref="SubScores"/> list, or among top-level dimensions.</param>
/// <param name="Score">
/// Computed score on a 0–100 scale, or <c>null</c> when insufficient data was available.
/// Leaf nodes convert their normalised 0–1 <see cref="WeightedComponent.Value"/> to 0–100 for a consistent scale at all levels.
/// </param>
/// <param name="Weight">
/// Declared weight of this node within its parent's scoring formula.
/// For top-level dimensions this equals the overall-score weight configured in
/// <see cref="Configuration.StockAnalysisOptions"/>.
/// For leaf nodes it equals the intra-dimension weight.
/// <c>0</c> for nodes that are not included in any parent roll-up (e.g. "Income", "Overall").
/// </param>
/// <param name="SubScores">
/// Child nodes.  Empty for leaf nodes.  Never <c>null</c> — use an empty collection expression
/// <c>[]</c> at construction time to avoid null checks at every render level.
/// </param>
public record ScoreDimension(
    string Name,
    string Label,
    string Description,
    int Order,
    double? Score,
    double Weight,
    IReadOnlyList<ScoreDimension> SubScores)
{
    /// <summary>
    /// Data coverage percentage (0–100): fraction of leaves that contributed a non-null score.
    /// Leaf nodes (empty SubScores): 100 when Score is non-null, 0 when null.
    /// Parent nodes: percentage of SubScores with a non-null Score.
    /// A score of 68 / 45% coverage is meaningfully different from 68 / 92% coverage.
    /// </summary>
    public double Coverage =>
        SubScores.Count == 0
            ? (Score.HasValue ? 100.0 : 0.0)
            : Math.Round(SubScores.Count(l => l.Score.HasValue) * 100.0 / SubScores.Count, 1);
}
