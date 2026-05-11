using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Models;

namespace BullMonitor.Data.Analysis.Interfaces;

/// <summary>
/// A plug-in scoring signal that contributes to the overall stock score.
/// Existing hand-crafted dimension scorers and ML models both implement this interface.
/// Registered as <c>AddSingleton&lt;IScoreContributor, T&gt;</c> — all implementations must be stateless.
/// </summary>
public interface IScoreContributor
{
    /// <summary>Unique name used in logging and diagnostics.</summary>
    string Name { get; }

    /// <summary>
    /// Relative weight of this contributor in the final weighted score.
    /// The scoring engine re-normalises dynamically when contributors return null.
    /// </summary>
    double Weight { get; }

    /// <summary>
    /// Computes the score contribution (0–100) for the given stock data snapshot.
    /// Return <c>null</c> when insufficient data is available — never return 0 to mean "no data".
    /// </summary>
    Task<ScoreResult?> ComputeAsync(StockAnalysisData data, CancellationToken cancellationToken);
}
