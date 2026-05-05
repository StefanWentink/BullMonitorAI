using BullMonitor.Data.Abstractions.Models;

namespace BullMonitor.Data.Analysis.Interfaces;

/// <summary>
/// Answers Q2: "I own these positions — which should I sell today, and what should I replace it with?"
/// </summary>
public interface IPortfolioIntelligenceService
{
    /// <summary>
    /// All current positions (net shares > 0) with thesis status, sorted by deterioration severity
    /// (Exit first, then Watch, then Intact; within each group worst ScoreDelta first).
    /// </summary>
    Task<IReadOnlyList<PortfolioPosition>> GetPositionHealthAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Single position detail with full pillar breakdown and all exit/watch signals.
    /// Returns null when the stock is not in the portfolio or has no open position.
    /// </summary>
    Task<PortfolioPosition?> GetPositionAsync(string symbol, CancellationToken cancellationToken);

    /// <summary>
    /// Top-N replacement candidates for a specific position being considered for exit.
    /// Candidates: active stocks not in portfolio, score ≥ threshold, score trending up.
    /// </summary>
    Task<IReadOnlyList<ReplacementCandidate>> GetReplacementCandidatesAsync(
        int stockId, int count, CancellationToken cancellationToken);

    /// <summary>
    /// Combined action list: positions with Exit or Watch status, paired with replacements for Exit.
    /// Ordered by urgency (Exit before Watch, then severity within each group).
    /// </summary>
    Task<IReadOnlyList<PortfolioAction>> GetPortfolioActionsAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Direct head-to-head switch analysis: "Should I replace <paramref name="fromStockId"/> with <paramref name="toStockId"/>?"
    /// Returns null when either stock is not found in the current ranked universe.
    /// </summary>
    Task<SwitchAnalysisResult?> GetSwitchAnalysisAsync(
        int fromStockId, int toStockId, CancellationToken cancellationToken);

    /// <summary>
    /// Proactive portfolio scan: for every held position, returns the top-N upgrade candidates
    /// from the top <c>ProactiveSwitchCandidatePoolSize</c> ranked stocks.
    /// Uses the ranked-stocks cache — fast, no extra DB round-trip.
    /// </summary>
    Task<IReadOnlyList<ProactiveSwitchResult>> GetProactiveSwitchOpportunitiesAsync(
        CancellationToken cancellationToken);
}
