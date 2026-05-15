using BullMonitor.Common.Utilities;
using BullMonitor.Data.Abstractions.Entities;

namespace BullMonitor.Data.Analysis.Services;

/// <summary>
/// Computes OLS-based velocity scores for four-pillar dimensions from historical snapshots.
/// <para>
/// Velocity windows (business-week-aligned to handle weekends and missed runs):
/// <list type="bullet">
///   <item>Foundation: 93 days (~1 quarter, quarterly changes, longest window for stable slope)</item>
///   <item>Trajectory: 28 days (~4 weeks, analyst revision cycles)</item>
///   <item>Timing: 21 days (~3 weeks, fresh edges — needs ≥2 points at weekly cadence)</item>
///   <item>Environment: 28 days (~4 weeks, technical setup — needs ≥3 points at weekly cadence)</item>
/// </list>
/// </para>
/// <para>
/// Sell signals (from design spec):
/// <list type="bullet">
///   <item>Environment hostile: Environment &lt; 30</item>
///   <item>Timing edge expired: Timing &lt; 30 AND TimingVelocity &lt; −2</item>
///   <item>Trajectory losing steam: Trajectory &lt; 50 AND TrajectoryVelocity &lt; −1</item>
///   <item>Foundation deteriorating: FoundationVelocity &lt; −0.2 (thesis broken)</item>
/// </list>
/// </para>
/// </summary>
internal static class VelocityComputer
{
    /// <summary>
    /// Computes all four velocity slopes from historical snapshots.
    /// Returns null for each velocity if insufficient data (need at least 3 snapshots per window).
    /// </summary>
    public static (double? Foundation, double? CurrentSignal, double? SignalMomentum, double? RelativePositioning)
        ComputeVelocities(List<StockScoreHistory> history)
    {
        var foundationVelocity = ComputeSlopeForPillar(history, h => h.FoundationScore, minPoints: 3);
        var currentSignalVelocity = ComputeSlopeForPillar(history, h => h.CurrentSignalScore, minPoints: 3);
        var signalMomentumVelocity = ComputeSlopeForPillar(history, h => h.SignalMomentumScore, minPoints: 2);
        var relativePositioningVelocity = ComputeSlopeForPillar(history, h => h.RelativePositioningScore, minPoints: 3);

        return (foundationVelocity, currentSignalVelocity, signalMomentumVelocity, relativePositioningVelocity);
    }

    /// <summary>
    /// Computes OLS slope (points per day) for a specific pillar score across historical snapshots.
    /// Returns null if fewer than <paramref name="minPoints"/> non-null values are available.
    /// </summary>
    private static double? ComputeSlopeForPillar(
        List<StockScoreHistory> history,
        Func<StockScoreHistory, double?> scoreSelector,
        int minPoints)
    {
        if (history.Count == 0) return null;

        // Extract non-null score values with their day offsets
        var points = history
            .Select(h => new { h.SnapshotDate, Score = scoreSelector(h) })
            .Where(p => p.Score.HasValue)
            .OrderBy(p => p.SnapshotDate)
            .ToList();

        if (points.Count < minPoints) return null;

        // Compute day offset from earliest date (X axis)
        var baseDate = points[0].SnapshotDate;
        var xyPairs = points
            .Select(p => (X: (double)(p.SnapshotDate.DayNumber - baseDate.DayNumber), Y: p.Score!.Value))
            .ToList();

        return CalculationUtilities.OlsSlope(xyPairs);
    }
}
