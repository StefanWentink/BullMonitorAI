namespace BullMonitor.Data.Abstractions.Models;

/// <summary>
/// In-memory velocity summary derived from the last N trading-day snapshots of
/// <c>StockScoreHistory</c>. Never stored in the database — always computed on demand
/// from the score-history window.
/// </summary>
public record ScoreVelocity
{
    /// <summary>
    /// Ordinary-least-squares slope of <c>OverallScore</c> over the last 20 trading days
    /// (score points per calendar day). Positive = rising, negative = falling.
    /// Null when fewer than 5 data points exist in the window.
    /// </summary>
    public double? ScoreTrend { get; init; }

    /// <summary>
    /// Rank today minus rank 20 days ago. Negative = improving (lower rank number is better).
    /// Null when rank data is unavailable for either endpoint.
    /// </summary>
    public int? RankDelta20D { get; init; }

    /// <summary>Score today minus score 30 days ago. Signed. Null when history window is insufficient.</summary>
    public double? ScoreDelta30D { get; init; }

    /// <summary>
    /// Momentum classification derived from <see cref="ScoreTrend"/> and <see cref="RankDelta20D"/>.
    /// <list type="bullet">
    ///   <item><c>Rising</c> — ScoreTrend &gt; 0.3/day AND RankDelta20D &lt; −10</item>
    ///   <item><c>Falling</c> — ScoreTrend &lt; −0.3/day OR RankDelta20D &gt; +20</item>
    ///   <item><c>Stable</c> — otherwise (sufficient data exists)</item>
    ///   <item><c>Insufficient data</c> — fewer than 5 data points</item>
    /// </list>
    /// </summary>
    public string Momentum { get; init; } = "Insufficient data";
}
