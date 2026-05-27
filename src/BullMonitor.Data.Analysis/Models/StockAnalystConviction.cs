namespace BullMonitor.Data.Analysis.Models;

/// <summary>
/// Per-stock aggregation of recent high-quality analyst signals.
/// Triggered by analysts with quality &gt; 85 who recently (14 days) issued an
/// Upgrade to Buy, Reiterated with PT raise, or Initiated coverage with Buy.
/// Grouped per company with all other recent analysts shown for context.
/// </summary>
public sealed record StockAnalystConviction
{
    public required int StockId { get; init; }
    public required string Symbol { get; init; }
    public required string Name { get; init; }

    /// <summary>0–100 composite conviction score.</summary>
    public double ConvictionScore { get; init; }

    /// <summary>Latest overall/final score from StockScoreHistory (null if no history).</summary>
    public double? OverallScore { get; init; }

    /// <summary>True when at least one qualifying analyst covers ≥5 stocks with quality ≥75.</summary>
    public bool HasStarAnalyst { get; init; }

    /// <summary>Number of qualifying analysts with ratings in the scoring window.</summary>
    public int QualifyingAnalystCount { get; init; }

    /// <summary>Average PT upside % across qualifying ratings (null if no PTs available).</summary>
    public double? AvgPriceTargetUpsidePercent { get; init; }

    /// <summary>Count of upgrade actions (sell→buy, hold→buy) in the window.</summary>
    public int UpgradeCount { get; init; }

    /// <summary>Count of PT raises in the window.</summary>
    public int PriceTargetRaiseCount { get; init; }

    /// <summary>Current stock price (most recent available).</summary>
    public decimal? CurrentPrice { get; init; }

    /// <summary>Analyst cards grouped by analyst — one card per qualifying analyst.</summary>
    public IReadOnlyList<AnalystConvictionCard> Analysts { get; init; } = [];

    /// <summary>Recent price history (last 90 days, weekly) for mini sparkline chart.</summary>
    public IReadOnlyList<PricePoint> PriceHistory { get; init; } = [];
}

/// <summary>
/// One card per analyst within a stock's conviction view.
/// Shows analyst credentials and their rating iterations (most recent in scoring window + last prior).
/// </summary>
public sealed record AnalystConvictionCard
{
    public required string AnalystName { get; init; }
    public string? AnalystFirm { get; init; }

    /// <summary>Fraction 0–1 of the analyst's historically successful calls.</summary>
    public double? SuccessRate { get; init; }

    /// <summary>Average return across all rated stocks (0.15 = 15%).</summary>
    public double? AvgReturn { get; init; }

    /// <summary>Analyst quality score 0–100.</summary>
    public double QualityScore { get; init; }

    /// <summary>
    /// Rating iterations for this analyst on this stock within the scoring window,
    /// plus the most recent prior iteration (before the window) if one exists.
    /// Ordered most-recent-first.
    /// </summary>
    public IReadOnlyList<AnalystConvictionRating> Iterations { get; init; } = [];

    /// <summary>Sum of weighted contributions from all in-window iterations.</summary>
    public double TotalContribution { get; init; }
}

/// <summary>
/// A single analyst rating event contributing to the stock-level conviction score.
/// Contains all sub-scores for full traceability.
/// </summary>
public sealed record AnalystConvictionRating
{
    public required DateOnly RatingDate { get; init; }
    public required string NewRating { get; init; }
    public string? Action { get; init; }
    public decimal? PriceTarget { get; init; }
    public decimal? PreviousPriceTarget { get; init; }

    /// <summary>
    /// Exponential recency weight (1.0 for today, decays with half-life of ~10 days).
    /// Null for the prior-to-window context row (not scored, included for context).
    /// </summary>
    public double? RecencyWeight { get; init; }

    /// <summary>Sub-score: PT upside contribution (0–30).</summary>
    public double PriceTargetUpsidePoints { get; init; }

    /// <summary>Sub-score: recommendation quality contribution (-20 to +25).</summary>
    public double RecommendationPoints { get; init; }

    /// <summary>Sub-score: rating shift/upgrade contribution (0–20).</summary>
    public double RatingShiftPoints { get; init; }

    /// <summary>Total weighted contribution of this rating to the stock score. 0 for context rows.</summary>
    public double TotalWeightedContribution { get; init; }

    /// <summary>Stock price near the rating date.</summary>
    public decimal? PriceAtRating { get; init; }

    /// <summary>True if this is a context-only row from before the scoring window.</summary>
    public bool IsPriorContext { get; init; }
}

/// <summary>Simple date+price tuple for sparkline charts.</summary>
public sealed record PricePoint(DateOnly Date, decimal Close);
