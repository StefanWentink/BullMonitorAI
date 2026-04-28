namespace BullMonitor.Data.Analysis.Models;

/// <summary>
/// A named sub-score component within a <see cref="ScoreResult"/>.
/// Used to expose individual model predictions inside a composite contributor leaf.
/// </summary>
/// <param name="Name">Machine-friendly model/group name (e.g. "outperformer_28d_28pct").</param>
/// <param name="Label">Short human-readable label (e.g. "28d 28%").</param>
/// <param name="Score">Score 0–100 (probability × 100).</param>
/// <param name="Weight">Declared weight of this sub-score within the parent composite.</param>
public sealed record ScoreSubResult(string Name, string Label, double Score, double Weight);

/// <summary>
/// Result from a single <see cref="Interfaces.IScoreContributor"/>.
/// Score is 0–100; null means data was unavailable (not zero — zero is a bearish signal).
/// <see cref="SubScores"/> carries per-model breakdown when the contributor is a composite ensemble.
/// </summary>
public sealed record ScoreResult(double Score, IReadOnlyList<ScoreSubResult>? SubScores = null);
