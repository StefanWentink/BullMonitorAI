namespace BullMonitor.Data.Analysis.Models;

/// <summary>
/// A single row in the ML forward-momentum leaderboard.
/// Sorted by <see cref="MlScore"/> descending — the probability that the stock
/// will be a top-quintile 28-day relative performer according to the
/// <c>MlForwardMomentum</c> contributor (Outperformer 50% + MarketRelative 20% + ConsensusMomentum 30%).
/// </summary>
public record MlLeaderboardEntry(
    int     StockId,
    string  Symbol,
    string  Name,
    string  Sector,
    string  Exchange,
    decimal? CurrentPrice,
    double?  OverallScore,
    double   MlScore,
    string   BuyAdvice);
