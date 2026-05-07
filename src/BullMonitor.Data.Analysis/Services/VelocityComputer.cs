using BullMonitor.Data.Abstractions.Entities;

namespace BullMonitor.Data.Analysis.Services;

/// <summary>
/// Computes OLS-based velocity scores for four-pillar dimensions from historical snapshots.
/// <para>
/// Velocity windows (from four-pillar design spec):
/// <list type="bullet">
///   <item>Foundation: 60 days (quarterly changes, longer window for stable slope)</item>
///   <item>Trajectory: 20 days (recognition building, medium window)</item>
///   <item>Timing: 5 days (fresh edges, short window for responsiveness)</item>
///   <item>Environment: 10 days (technical setup, medium-short window)</item>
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
    public static (double? Foundation, double? Trajectory, double? Timing, double? Environment)
        ComputeVelocities(List<StockScoreHistory> history)
    {
        var foundationVelocity = ComputeSlopeForPillar(history, h => h.FourPillarFoundationScore, minPoints: 3);
        var trajectoryVelocity = ComputeSlopeForPillar(history, h => h.TrajectoryScore, minPoints: 3);
        var timingVelocity = ComputeSlopeForPillar(history, h => h.TimingScore, minPoints: 2); // 5d window is short, allow 2 points
        var environmentVelocity = ComputeSlopeForPillar(history, h => h.EnvironmentScore, minPoints: 3);

        return (foundationVelocity, trajectoryVelocity, timingVelocity, environmentVelocity);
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

        return OlsSlope(xyPairs);
    }

    /// <summary>
    /// Ordinary least-squares slope computation for (X, Y) pairs.
    /// Returns slope in Y-units per X-unit (e.g., score points per day).
    /// </summary>
    private static double? OlsSlope(List<(double X, double Y)> points)
    {
        if (points.Count < 2) return null;

        var n = points.Count;
        var meanX = points.Average(p => p.X);
        var meanY = points.Average(p => p.Y);

        double numerator = 0.0;
        double denominator = 0.0;

        foreach (var (x, y) in points)
        {
            numerator += (x - meanX) * (y - meanY);
            denominator += (x - meanX) * (x - meanX);
        }

        return denominator == 0 ? 0.0 : numerator / denominator;
    }
}
