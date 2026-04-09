namespace BullMonitor.Mine.Abstractions.TipRanks;

/// <summary>
/// Aggregated insider buy/sell activity for a single stock over the trailing 90 days,
/// derived from TipRanks insider trading disclosures.
/// </summary>
public sealed class InsiderActivityData
{
    public required string Symbol { get; init; }
    public DateTime AsOfDate { get; init; }

    /// <summary>Total insider buy transactions in the last 90 days.</summary>
    public int BuyCount { get; init; }
    /// <summary>Total insider sell transactions in the last 90 days.</summary>
    public int SellCount { get; init; }
    /// <summary>Number of distinct insiders who bought in the last 90 days.</summary>
    public int BuyersCount { get; init; }
    /// <summary>Number of distinct insiders who sold in the last 90 days.</summary>
    public int SellersCount { get; init; }
}
