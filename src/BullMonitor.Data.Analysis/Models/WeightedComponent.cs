namespace BullMonitor.Data.Analysis.Models;

/// <summary>
/// A declared scoring input and its contribution record within a <see cref="ScoreResult"/>.
/// All components — including those with no available data — are stored so that the full
/// signal set is visible in the detail view.  A null <see cref="Value"/> means the data source
/// did not supply this signal; it is already penalised via the non-linear coverage multiplier.
/// </summary>
/// <param name="Name">Short machine-friendly identifier (e.g. "ZacksRank").</param>
/// <param name="Description">Human-readable explanation of what the component measures.</param>
/// <param name="Value">The normalised 0–1 input value, or null when data is unavailable.</param>
/// <param name="Weight">The declared weight of this component in the scoring formula.</param>
public record WeightedComponent(string Name, string Description, double? Value, double Weight);
