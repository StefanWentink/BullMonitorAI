namespace BullMonitor.Mine.Abstractions.TipRanks;

/// <summary>
/// TipRanks Smart Score snapshot for a single stock.
/// Composite score 1–10 combining analyst ratings, insider activity,
/// hedge-fund activity, blogger sentiment, news sentiment, fundamentals,
/// and technical signals.
/// </summary>
public sealed class SmartScoreData
{
    public required string Symbol { get; init; }
    public DateTime AsOfDate { get; init; }
    /// <summary>Composite score 1–10; 10 = highest conviction.</summary>
    public int? Value { get; init; }
}
