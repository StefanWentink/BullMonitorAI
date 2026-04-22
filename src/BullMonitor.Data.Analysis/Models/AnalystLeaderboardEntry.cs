namespace BullMonitor.Data.Analysis.Models;

/// <summary>
/// Aggregated analyst performance entry for the leaderboard view.
/// One row per unique (AnalystName, AnalystFirm) pair derived from TipRanksAnalystRatings.
/// </summary>
public class AnalystLeaderboardEntry
{
    public required string AnalystName { get; init; }
    public string? AnalystFirm { get; init; }

    /// <summary>Composite quality score 0–100 derived from SuccessRate and AvgReturn.</summary>
    public double QualityScore { get; init; }

    /// <summary>Fraction of analyst's historical calls that were profitable (0–1).</summary>
    public double? SuccessRate { get; init; }

    /// <summary>Average return across all rated stocks (0.15 = 15 %).</summary>
    public double? AvgReturn { get; init; }

    /// <summary>Total rating events across all time.</summary>
    public int TotalRatings { get; init; }

    /// <summary>Buy-equivalent ratings published within the look-back window.</summary>
    public int RecentBuyCount { get; init; }

    /// <summary>Distinct stocks this analyst has rated.</summary>
    public int StocksCount { get; init; }

    /// <summary>Date of the analyst's most recent rating event.</summary>
    public DateOnly MostRecentRatingDate { get; init; }

    /// <summary>
    /// Buy-equivalent picks published within the recent pick window (last 90 days by default).
    /// Populated by <c>GetAnalystLeaderboard</c> for the leaderboard accordion display.
    /// </summary>
    public IReadOnlyList<AnalystPickedStock> RecentPicks { get; init; } = [];
}
