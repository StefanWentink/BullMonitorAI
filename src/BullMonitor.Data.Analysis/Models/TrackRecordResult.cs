namespace BullMonitor.Data.Analysis.Models;

/// <summary>
/// Track record analysis: correlates past scores with subsequent price returns
/// to demonstrate predictive power of the scoring engine.
/// </summary>
public class TrackRecordResult
{
    /// <summary>Number of score-return pairs analysed.</summary>
    public int TotalObservations { get; init; }

    /// <summary>Date range covered.</summary>
    public DateOnly EarliestDate { get; init; }
    public DateOnly LatestDate { get; init; }

    /// <summary>Performance by score bucket.</summary>
    public IReadOnlyList<ScoreBucket> Buckets { get; init; } = [];

    /// <summary>Overall hit rate: % of high-score observations (≥70) that had positive forward returns.</summary>
    public double HitRate7d { get; init; }
    public double HitRate14d { get; init; }
    public double HitRate28d { get; init; }
}

/// <summary>
/// A single score-range bucket with average forward returns.
/// </summary>
public record ScoreBucket
{
    public required string Label { get; init; }
    public int MinScore { get; init; }
    public int MaxScore { get; init; }
    public int Count { get; init; }

    /// <summary>Average forward return after 7 calendar days (as percentage, e.g. 2.5 = +2.5%).</summary>
    public double? AvgReturn7d { get; init; }

    /// <summary>Average forward return after 14 calendar days.</summary>
    public double? AvgReturn14d { get; init; }

    /// <summary>Average forward return after 28 calendar days.</summary>
    public double? AvgReturn28d { get; init; }

    /// <summary>% of observations in this bucket with positive 14d return.</summary>
    public double WinRate14d { get; init; }
}
