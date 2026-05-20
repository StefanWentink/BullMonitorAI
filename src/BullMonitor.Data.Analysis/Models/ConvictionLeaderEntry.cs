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
}
