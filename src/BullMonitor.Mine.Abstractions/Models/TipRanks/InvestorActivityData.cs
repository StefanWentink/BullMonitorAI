namespace BullMonitor.Mine.Abstractions.TipRanks;

/// <summary>
/// Retail and institutional investor portfolio activity for a single stock,
/// derived from TipRanks portfolio tracking across all investor types.
/// </summary>
public sealed class InvestorActivityData
{
    public required string Symbol { get; init; }
    public DateTime AsOfDate { get; init; }

    /// <summary>Aggregate investor sentiment score 0–1 (higher = more bullish).</summary>
    public double? Score { get; init; }
    /// <summary>"positive" | "neutral" | "negative".</summary>
    public string? Sentiment { get; init; }
    /// <summary>Number of TipRanks portfolios currently holding this stock.</summary>
    public int? Holding { get; init; }
    /// <summary>7-day change in portfolio allocation (fraction).</summary>
    public double? Change7Days { get; init; }
    /// <summary>30-day change in portfolio allocation (fraction).</summary>
    public double? Change30Days { get; init; }
    /// <summary>Average percent of portfolio allocated to this stock.</summary>
    public double? PercentAllocated { get; init; }
}
