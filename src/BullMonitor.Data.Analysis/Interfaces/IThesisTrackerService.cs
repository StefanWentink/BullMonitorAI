namespace BullMonitor.Data.Analysis.Interfaces;

/// <summary>
/// F27.6 — Thesis Tracker: stores the scoring rationale at buy time
/// and monitors for degradation of the original thesis.
/// </summary>
public interface IThesisTrackerService
{
    /// <summary>
    /// Captures the current scoring breakdown for a stock and stores it as the entry thesis.
    /// Called when a buy transaction is registered.
    /// </summary>
    Task CaptureThesisAsync(int stockId, decimal entryPrice, DateOnly entryDate, CancellationToken cancellationToken);

    /// <summary>
    /// Evaluates all active theses against current scores.
    /// Returns a list of positions where the original thesis has degraded significantly.
    /// </summary>
    Task<IReadOnlyList<ThesisDegradationAlert>> EvaluateAllAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Marks a thesis as inactive (position closed).
    /// </summary>
    Task CloseThesisAsync(int stockId, DateOnly exitDate, CancellationToken cancellationToken);
}

/// <summary>
/// Alert raised when a position's original thesis has degraded.
/// </summary>
public record ThesisDegradationAlert(
    int StockId,
    string Symbol,
    string StockName,
    DateOnly EntryDate,
    double EntryScore,
    double CurrentScore,
    double ScoreDrop,
    IReadOnlyList<LeafDegradation> DegradedLeaves,
    string Summary);

/// <summary>
/// A single leaf that was strong at entry but has since weakened.
/// </summary>
public record LeafDegradation(
    string LeafName,
    string Pillar,
    double EntryScore,
    double CurrentScore,
    double Drop);
