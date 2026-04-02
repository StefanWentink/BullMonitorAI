using BullMonitor.Mine.Abstractions.Interfaces;

namespace BullMonitor.Mine.Abstractions;

/// <summary>
/// Bullish/bearish sentiment for a single time period.
/// </summary>
public class SentimentPeriod
{
    public DateTime Date { get; init; }
    public double? BullishPercent { get; init; }
    public double? BearishPercent { get; init; }
}

/// <summary>
/// News buzz metrics: article volume relative to the weekly average.
/// </summary>
public class SentimentBuzz
{
    public int? ArticlesInLastWeek { get; init; }
    public double? WeeklyAverage { get; init; }
    /// <summary>Ratio of articles in last week to weekly average (>1 = above average).</summary>
    public double? Score { get; init; }
    public int? PositiveArticlesLastWeek { get; init; }
    /// <summary>Current week / weekly average ratio (same as Score but explicit name).</summary>
    public double? BuzzRatio { get; init; }
}

/// <summary>
/// News sentiment snapshot for a stock.
/// </summary>
public class SentimentData
{
    public required string Symbol { get; init; }
    public DateTime AsOfDate { get; init; }
    /// <summary>Overall sentiment score (0–1, higher = more bullish).</summary>
    public double? Score { get; init; }
    public double? SectorAverageScore { get; init; }
    public int? ArticlesMentionStock { get; init; }
    public List<SentimentPeriod> SentimentOverTime { get; init; } = [];
    public SentimentBuzz? Buzz { get; init; }
    /// <summary>Ratio of positive articles (0–1).</summary>
    public double? PositiveRatio { get; init; }
    /// <summary>Ratio of negative articles (0–1).</summary>
    public double? NegativeRatio { get; init; }
    /// <summary>TipRanks sentiment label: "positive", "neutral", or "negative".</summary>
    public string? SentimentLabel { get; init; }
}

/// <summary>
/// Result wrapper for sentiment queries.
/// </summary>
public class SentimentResult : ProviderJsonResult, IProviderResultFactory<SentimentResult>
{
    public SentimentData? Data { get; init; }

    public static SentimentResult CreateFailure(ProviderResult source) => new()
    {
        Symbol = source.Symbol,
        ProviderName = source.ProviderName,
        IsSuccess = false,
        IsNotFound = source.IsNotFound,
        ErrorMessage = source.ErrorMessage
    };
}
