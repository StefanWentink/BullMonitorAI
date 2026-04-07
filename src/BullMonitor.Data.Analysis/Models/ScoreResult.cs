namespace BullMonitor.Data.Analysis.Models;

/// <summary>
/// Result of a weighted score computation: the final 0–100 score plus all declared components.
/// <para>
/// Every component is stored regardless of whether its <see cref="WeightedComponent.Value"/> is
/// present; a null value indicates that data was unavailable for that signal.  The non-linear
/// coverage penalty applied during <c>WeightedScore</c> already accounts for missing weight.
/// </para>
/// </summary>
public record ScoreResult(double? Score, IReadOnlyList<WeightedComponent> Components);
