using BullMonitor.Mine.Abstractions.Interfaces;

namespace BullMonitor.Mine.Abstractions;

/// <summary>
/// Represents a single rating event (upgrade/downgrade/initiation)
/// </summary>
public class RatingEvent
{
    public required string Symbol { get; init; }
    /// <summary>TipRanks _id — used as deduplication key when persisting individual rating events.</summary>
    public string? ExternalId { get; init; }
    public DateOnly Date { get; init; }
    public required string AnalystFirm { get; init; }
    public string? AnalystName { get; init; }
    public string? PreviousRating { get; init; }
    public required string NewRating { get; init; }
    public RatingAction Action { get; init; }
    public decimal? PriceTarget { get; init; }
    public decimal? PreviousPriceTarget { get; init; }
    public string? NewsTitle { get; init; }
    public string? NewsUrl { get; init; }
    /// <summary>Analyst rank among all TipRanks analysts (lower = better).</summary>
    public int? AnalystRank { get; init; }
    /// <summary>Ratio of successful predictions (0–1).</summary>
    public double? AnalystSuccessRate { get; init; }
    /// <summary>Analyst average return across all rated stocks.</summary>
    public double? AnalystAvgReturn { get; init; }
}

/// <summary>
/// Rating action types
/// </summary>
public enum RatingAction
{
    Upgrade,
    Downgrade,
    Initiated,
    Reiterated,
    Maintained
}

/// <summary>
/// Represents current analyst consensus
/// </summary>
public class RatingConsensus
{
    public required string Symbol { get; init; }
    public DateOnly AsOfDate { get; init; }
    // All-analyst consensus
    public int BuyCount { get; init; }
    public int HoldCount { get; init; }
    public int SellCount { get; init; }
    public int TotalAnalysts => BuyCount + HoldCount + SellCount;
    public decimal? AveragePriceTarget { get; init; }
    public decimal? HighPriceTarget { get; init; }
    public decimal? LowPriceTarget { get; init; }
    public string? ConsensusRating { get; init; }
    /// <summary>Upside from current price to consensus price target (0.06 = 6%).</summary>
    public double? UpsidePercent { get; init; }
    /// <summary>Date of the most recent analyst rating.</summary>
    public DateOnly? LastRatingDate { get; init; }
    // Best (top-rated) analysts only
    public int BestBuyCount { get; init; }
    public int BestHoldCount { get; init; }
    public int BestSellCount { get; init; }
    public int BestTotalAnalysts => BestBuyCount + BestHoldCount + BestSellCount;
    public decimal? BestAveragePriceTarget { get; init; }
    public decimal? BestHighPriceTarget { get; init; }
    public decimal? BestLowPriceTarget { get; init; }
    public string? BestConsensusRating { get; init; }
    public double? BestUpsidePercent { get; init; }
}

/// <summary>Monthly snapshot of analyst consensus counts over time.</summary>
public class ConsensusSnapshot
{
    public DateOnly Date { get; init; }
    public int Buy { get; init; }
    public int Hold { get; init; }
    public int Sell { get; init; }
    public int StrongBuy { get; init; }
    public int StrongSell { get; init; }
    public int TotalAnalysts => Buy + Hold + Sell;
    public string? ConsensusRating { get; init; }
    /// <summary>
    /// <c>true</c> = top-ranked ("best") analysts only; <c>false</c> = all covering analysts.
    /// </summary>
    public bool IsTopAnalysts { get; init; }
}

/// <summary>
/// Result wrapper for rating queries
/// </summary>
public record RatingResult : ProviderJsonResult, IProviderResultFactory<RatingResult>
{
    public List<RatingEvent> Events { get; init; } = [];
    public RatingConsensus? Consensus { get; init; }
    /// <summary>Monthly historical consensus snapshots, newest first.</summary>
    public List<ConsensusSnapshot> ConsensusHistory { get; init; } = [];

    public static RatingResult CreateFailure(ProviderResult source) => new()
    {
        Symbol = source.Symbol,
        ProviderName = source.ProviderName,
        IsSuccess = false,
        IsNotFound = source.IsNotFound,
        ErrorMessage = source.ErrorMessage
    };
}
