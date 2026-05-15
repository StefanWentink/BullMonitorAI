namespace BullMonitor.Data.Abstractions.Models;

/// <summary>
/// How strongly the qualifying alternative count supports selling the held position.
/// Derived from <see cref="ProactiveSwitchResult.QualifyingAlternativeCount"/>.
/// </summary>
public enum SellConviction
{
    /// <summary>1–2 qualifying alternatives — worth watching but not yet decisive.</summary>
    Low = 1,
    /// <summary>3–4 qualifying alternatives — meaningful signal, review thesis.</summary>
    Moderate = 2,
    /// <summary>5+ qualifying alternatives — strong evidence the position has been outpaced; consider switching.</summary>
    High = 3,
}

/// <summary>
/// A proactively surfaced upgrade opportunity for a held position.
/// Ranks not-yet-held stocks by how much better they look right now
/// compared to what is already owned.
/// </summary>
public record ProactiveSwitchOpportunity
{
    public required int StockId { get; init; }
    public required string Symbol { get; init; }
    public required string Name { get; init; }
    public required string Sector { get; init; }
    public decimal? CurrentPrice { get; init; }
    public double? OverallScore { get; init; }
    public double? ScoreVelocity28d { get; init; }
    public int? CurrentRank { get; init; }
    public string BuyAdvice { get; init; } = "";

    /// <summary>Raw score improvement over the held position (before transaction friction).</summary>
    public double ScoreImprovement { get; init; }

    /// <summary>Four-pillar ConvictionScore (multiplicative blend). Null when ring engine is inactive.</summary>
    public double? ConvictionScore { get; init; }

    /// <summary>Four-pillar Foundation score of the candidate. Null when unavailable.</summary>
    public double? FoundationScore { get; init; }

    /// <summary>Current Signal score of the candidate. Null when unavailable.</summary>
    public double? CurrentSignalScore { get; init; }

    /// <summary>Signal Momentum score of the candidate. Null when unavailable.</summary>
    public double? SignalMomentumScore { get; init; }

    /// <summary>Relative Positioning score of the candidate. Null when unavailable.</summary>
    public double? RelativePositioningScore { get; init; }

    /// <summary>
    /// Net benefit after transaction cost penalty.
    /// <c>SwitchScore = scoreImprovement + momentum_delta × 2 − TransactionCostPenalty</c>.
    /// </summary>
    public double NetBenefit { get; init; }

    /// <summary>Top reasons this is a better position right now.</summary>
    public IReadOnlyList<string> Reasons { get; init; } = [];
}

/// <summary>
/// All proactive switch opportunities for a single held position.
/// </summary>
public record ProactiveSwitchResult
{
    public required int HeldStockId { get; init; }
    public required string HeldSymbol { get; init; }
    public double? HeldScore { get; init; }
    public double? HeldVelocity28d { get; init; }
    public double? HeldPriceReturnSinceEntry { get; init; }

    /// <summary>
    /// Candidates ranked by NetBenefit descending. Empty when no candidate clears the
    /// configured <c>SwitchMinNetBenefit</c> threshold.
    /// </summary>
    public IReadOnlyList<ProactiveSwitchOpportunity> Candidates { get; init; } = [];

    /// <summary>
    /// Total number of candidates that cleared <c>SwitchMinNetBenefit</c> in the full pool
    /// — before the top-N cap was applied.  Higher counts strengthen the sell case.
    /// </summary>
    public int QualifyingAlternativeCount { get; init; }

    /// <summary>
    /// Categorical sell conviction derived from <see cref="QualifyingAlternativeCount"/>:
    /// Low (1–2), Moderate (3–4), High (5+).
    /// </summary>
    public SellConviction SellConviction { get; init; }
}
