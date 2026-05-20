namespace BullMonitor.Data.Analysis.Models;

/// <summary>
/// Ranking momentum dashboard entry — tracks TipRanks SmartScore and Zacks rank
/// trajectory over 4 weeks with price context and recency-weighted delta scoring.
/// </summary>
public sealed class RankingMomentumEntry
{
    public int StockId { get; init; }
    public required string Symbol { get; init; }
    public required string Name { get; init; }
    public string? Sector { get; init; }
    public decimal? CurrentPrice { get; init; }

    /// <summary>Latest overall/final score from StockScoreHistory (null if no history).</summary>
    public double? OverallScore { get; init; }

    /// <summary>Composite momentum score (0–100) combining rank trajectory, price development, and deltas.</summary>
    public double MomentumScore { get; init; }

    /// <summary>Weekly TipRanks SmartScore snapshots (index 0 = most recent Monday, 3 = 4 weeks ago).</summary>
    public IReadOnlyList<int?> TipRanksScores { get; init; } = [];

    /// <summary>Weekly Zacks rank snapshots (index 0 = most recent Monday, 3 = 4 weeks ago). 1=best, 5=worst.</summary>
    public IReadOnlyList<byte?> ZacksRanks { get; init; } = [];

    /// <summary>Price return over the 4-week window as percentage.</summary>
    public double? PriceReturnPercent { get; init; }

    /// <summary>SPY return over the same window — for relative comparison.</summary>
    public double? MarketReturnPercent { get; init; }

    /// <summary>Price vs market (relative return).</summary>
    public double? RelativeReturnPercent { get; init; }

    /// <summary>Breakdown: TipRanks rank component (normalised 0–40).</summary>
    public double TipRanksComponent { get; init; }

    /// <summary>Breakdown: Zacks rank component (normalised 0–40).</summary>
    public double ZacksComponent { get; init; }

    /// <summary>Breakdown: Delta/trajectory component (0–30).</summary>
    public double DeltaComponent { get; init; }

    /// <summary>Breakdown: Price relative component (-20 to +20).</summary>
    public double PriceComponent { get; init; }
}
