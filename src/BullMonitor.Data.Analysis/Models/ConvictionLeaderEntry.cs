namespace BullMonitor.Data.Analysis.Models;

/// <summary>
/// Cross-metric conviction leader — stocks that score well across the Overall Score engine,
/// Analyst Conviction, and Ranking Momentum metrics simultaneously.
/// </summary>
public sealed class ConvictionLeaderEntry
{
    public int StockId { get; init; }
    public required string Symbol { get; init; }
    public required string Name { get; init; }
    public string? Sector { get; init; }
    public decimal? CurrentPrice { get; init; }

    /// <summary>Blended conviction score (0–100) combining all three metrics.</summary>
    public double CompositeScore { get; init; }

    /// <summary>Overall score from StockScoreHistory (ring engine FinalScore, 0–100).</summary>
    public double OverallScore { get; init; }

    /// <summary>Analyst Conviction tab score (0–100), null if not in that list.</summary>
    public double? AnalystConvictionScore { get; init; }

    /// <summary>Ranking Momentum tab score (0–100), null if not in that list.</summary>
    public double? MomentumScore { get; init; }

    /// <summary>7-day score velocity from StockScoreHistory.</summary>
    public double? Velocity7d { get; init; }

    /// <summary>True when a star analyst (≥5 stocks, quality ≥75) covers this stock.</summary>
    public bool HasStarAnalyst { get; init; }

    /// <summary>Number of metrics (out of 3) the stock qualifies for.</summary>
    public int MetricCount { get; init; }

    /// <summary>
    /// Percentile rank (0–1, higher = better) of <see cref="OverallScore"/> (ConvictionScore)
    /// within the current candidate set. Null if the candidate set was too small to rank.
    /// </summary>
    public double? ConvictionPercentile { get; init; }

    /// <summary>
    /// Percentile rank (0–1, higher = better) of RelativePositioningScore within the current
    /// candidate set. Null if the stock has no RelativePositioningScore or the set is too small.
    /// </summary>
    public double? RelativePositioningPercentile { get; init; }

    /// <summary>
    /// True when the stock independently ranks in the top 30% (percentile ≥ 0.70) on BOTH
    /// ConvictionScore AND RelativePositioning simultaneously — the dual-percentile intersection
    /// validated by backtesting (tst/BullMonitor.Backtest) as the best-performing selection
    /// criterion found to date (+5.6% excess 30d return, 54% hit rate, 17% top-10% rate vs.
    /// 10% baseline). See docs/BacktestResults/Intersection__ConvictionScore_RelativePositioning__p70_.md.
    /// </summary>
    public bool IsBestPick { get; init; }

    /// <summary>Risk gate result; null when the stock is not in the current ranked list.</summary>
    public RiskAssessment? Risk { get; init; }
}
