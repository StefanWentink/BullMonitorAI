namespace BullMonitor.Data.Abstractions.Models;

/// <summary>
/// A stock recommended to replace an exiting portfolio position.
/// </summary>
public record ReplacementCandidate
{
    public required int StockId { get; init; }
    public required string Symbol { get; init; }
    public required string Name { get; init; }

    public double CurrentScore { get; init; }
    public int? CurrentRank { get; init; }

    /// <summary>"Rising" / "Stable" / "Falling".</summary>
    public string ScoreMomentum { get; init; } = "";

    /// <summary>OverallScore delta vs. 7 days ago. Positive = rising. Null when no baseline.</summary>
    public double? ScoreVelocity7d { get; init; }

    /// <summary>OverallScore delta vs. 28 days ago. Positive = rising. Null when no baseline.</summary>
    public double? ScoreVelocity28d { get; init; }

    /// <summary>Investment profile label, e.g. "Long Term Buy · Diamond".</summary>
    public string InvestmentProfile { get; init; } = "";

    /// <summary>CurrentScore minus the exited position's CurrentScore.</summary>
    public double ScoreImprovement { get; init; }

    /// <summary>
    /// Net benefit after applying transaction cost penalty.
    /// Positive = worthwhile switch. Negative = not worth the friction.
    /// </summary>
    public double NetBenefit { get; init; }

    /// <summary>Top 3 reasons this candidate is recommended.</summary>
    public IReadOnlyList<string> Reasons { get; init; } = [];
}
