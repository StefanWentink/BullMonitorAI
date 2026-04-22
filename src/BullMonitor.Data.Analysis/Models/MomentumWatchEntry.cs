namespace BullMonitor.Data.Analysis.Models;

/// <summary>
/// One row in the "Must Watch" momentum-alert list.
/// Stocks qualify when meaningful momentum signals fire AND the stock demonstrates
/// quality across at least two scoring dimensions (conviction, momentum, fundamentals, growth).
/// </summary>
public class MomentumWatchEntry
{
    public int StockId { get; init; }
    public required string Symbol { get; init; }
    public required string Name { get; init; }
    public required string Sector { get; init; }
    public required string Exchange { get; init; }

    public decimal? CurrentPrice { get; init; }

    /// <summary>Current overall quality score (0–100). Null when scoring data is unavailable.</summary>
    public double? OverallScore { get; init; }

    /// <summary>Analyst conviction dimension score (0–100): buy%, PT upside, top-analyst coverage.</summary>
    public double? AnalystConvictionScore { get; init; }

    /// <summary>Momentum dimension score (0–100): price trend, RS rating, short-term technical signals.</summary>
    public double? MomentumDimensionScore { get; init; }

    /// <summary>Fundamental quality score (0–100): earnings quality, margins, debt levels.</summary>
    public double? FundamentalScore { get; init; }

    /// <summary>Growth trajectory score (0–100): EPS growth, revenue growth, forward estimates.</summary>
    public double? GrowthScore { get; init; }

    /// <summary>Strong Sell / Sell / Hold / Buy / Strong Buy.</summary>
    public required string BuyAdvice { get; init; }

    /// <summary>True when a top-rated analyst (quality ≥ 60) issued a buy in the last 90 days.</summary>
    public bool IsTopAnalystPick { get; init; }

    /// <summary>OverallScore delta vs. the last persisted snapshot. Null when no baseline exists.</summary>
    public double? ScoreVelocity { get; init; }

    /// <summary>
    /// Composite momentum alert score (0–100): average signal strength × combo-multiplier.
    /// Represents how strongly the stock is flashing momentum right now.
    /// </summary>
    public double MomentumScore { get; init; }

    /// <summary>All momentum signals that fired for this stock, ordered by Strength descending.</summary>
    public IReadOnlyList<MomentumSignal> Signals { get; init; } = [];
}
