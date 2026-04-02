namespace BullMonitor.Mine.Abstractions.TipRanks;

/// <summary>
/// Financial blogger consensus (SeekingAlpha, MotleyFool, etc.) for a single stock.
/// Distinct from institutional analyst consensus and news sentiment.
/// </summary>
public sealed class BloggerSentimentData
{
    public required string Symbol { get; init; }
    public DateTime AsOfDate { get; init; }

    /// <summary>"positive" | "neutral" | "negative".</summary>
    public string? Signal { get; init; }

    public int? PositiveCount { get; init; }
    public int? NeutralCount { get; init; }
    public int? NegativeCount { get; init; }
    public int? TotalCount { get; init; }

    /// <summary>Fraction of articles rated bullish (0.92 = 92%).</summary>
    public double? RatioPositive { get; init; }
}
