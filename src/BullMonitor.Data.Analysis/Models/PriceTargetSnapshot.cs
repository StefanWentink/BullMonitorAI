namespace BullMonitor.Data.Analysis.Models;

/// <summary>
/// Snapshot of all three price target computations at a single reference date.
/// </summary>
public sealed record PriceTargetSnapshot(
    /// <summary>Simple unweighted average PT across all live analysts.</summary>
    double RawPt,
    /// <summary>Number of analysts contributing to <see cref="RawPt"/>.</summary>
    int RawAnalystCount,
    /// <summary>Quality × recency weighted average PT.</summary>
    double WeightedPt,
    /// <summary>
    /// Coverage confidence [0, 1]: combines analyst count (diminishing above 10) with average quality.
    /// Higher = more trustworthy weighted PT. Use to flag "low confidence" in the UI.
    /// </summary>
    double CoverageConfidence,
    /// <summary>Simple average PT restricted to top-ranked analysts (rank ≤ 100). Null when none qualify.</summary>
    double? TopAnalystPt,
    /// <summary>Number of top-ranked analysts contributing to <see cref="TopAnalystPt"/>.</summary>
    int TopAnalystCount)
{
    public static readonly PriceTargetSnapshot Empty = new(0, 0, 0, 0, null, 0);
}

/// <summary>
/// One weekly data point in the analyst PT time series.
/// Carries all three PT computations plus metadata for the chart.
/// </summary>
public sealed record PriceTargetSeriesPoint(
    /// <summary>The Sunday that starts this ISO week.</summary>
    DateOnly WeekStart,
    /// <summary>All three PT values and metadata for this week.</summary>
    PriceTargetSnapshot Snapshot);
