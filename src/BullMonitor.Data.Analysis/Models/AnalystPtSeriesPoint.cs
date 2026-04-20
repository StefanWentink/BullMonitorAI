namespace BullMonitor.Data.Analysis.Models;

/// <summary>
/// One weekly data point in the analyst PT consensus series.
/// Both the unweighted simple average and the quality-time-weighted average
/// are pre-computed on the backend so the chart component only needs to
/// map dates to SVG coordinates.
/// </summary>
public sealed record AnalystPtSeriesPoint(
    /// <summary>The Sunday that starts this ISO week.</summary>
    DateOnly WeekStart,
    /// <summary>Unweighted average price target across all live analysts this week.</summary>
    decimal SimplePt,
    /// <summary>Quality × time-decay weighted average PT relative to each week's Wednesday reference point.</summary>
    decimal QualityWeightedPt);
