namespace BullMonitor.Backtest.Models;

/// <summary>
/// Downside view of a set of picks (30d horizon). Returns are winsorized like the other
/// aggregates so one extreme outlier cannot hide the risk picture.
/// </summary>
internal sealed record DownsideStats(
    int Count,
    double AvgReturn30d,
    /// <summary>10th percentile 30d return: "in a bad month, I lose at least this much".</summary>
    double P10Return30d,
    double WorstReturn30d,
    /// <summary>Average worst close-to-close dip (vs entry) inside the 30d holding period.</summary>
    double AvgMaxDrawdown30d,
    double WorstMaxDrawdown30d,
    /// <summary>Share of picks that ended the 30d period below entry.</summary>
    double LossRate30d,
    /// <summary>Average return divided by standard deviation of returns (Sharpe-style, unannualised).</summary>
    double ReturnPerRisk,
    /// <summary>Average return divided by downside deviation (Sortino-style, unannualised).</summary>
    double ReturnPerDownsideRisk);

internal static class DownsideMetrics
{
    private const double ReturnCap = 1.0;

    /// <summary>Picks with risk level at or above this are what the risk gate calls "Avoid".</summary>
    internal const int AvoidLevel = 4;

    internal static DownsideStats? Compute(IEnumerable<PickResult> picks)
    {
        var withReturn = picks.Where(p => p.Return30d.HasValue).ToList();
        if (withReturn.Count == 0) return null;

        var returns = withReturn
            .Select(p => Math.Clamp(p.Return30d!.Value, -ReturnCap, ReturnCap))
            .OrderBy(r => r)
            .ToList();

        var drawdowns = withReturn
            .Where(p => p.MaxDrawdown30d.HasValue)
            .Select(p => p.MaxDrawdown30d!.Value)
            .ToList();

        var mean = returns.Average();
        var stdDev = StandardDeviation(returns, mean);
        var downsideDev = Math.Sqrt(returns.Sum(r => r < 0 ? r * r : 0) / returns.Count);

        return new DownsideStats(
            Count: returns.Count,
            AvgReturn30d: mean,
            P10Return30d: Percentile(returns, 0.10),
            WorstReturn30d: returns[0],
            AvgMaxDrawdown30d: drawdowns.Count > 0 ? drawdowns.Average() : 0,
            WorstMaxDrawdown30d: drawdowns.Count > 0 ? drawdowns.Min() : 0,
            LossRate30d: (double)returns.Count(r => r < 0) / returns.Count,
            ReturnPerRisk: stdDev > 0 ? mean / stdDev : 0,
            ReturnPerDownsideRisk: downsideDev > 0 ? mean / downsideDev : 0);
    }

    /// <summary>Picks the risk gate would have allowed (level 1-3). Picks without a level count as allowed.</summary>
    internal static DownsideStats? ComputeGated(IEnumerable<PickResult> picks) =>
        Compute(picks.Where(p => (p.RiskLevel ?? 1) < AvoidLevel));

    /// <summary>Picks the risk gate would have flagged "Avoid" (level 4-5).</summary>
    internal static DownsideStats? ComputeAvoided(IEnumerable<PickResult> picks) =>
        Compute(picks.Where(p => (p.RiskLevel ?? 1) >= AvoidLevel));

    /// <summary>Per risk check: stats of picks where it fired vs picks where it did not.</summary>
    internal static IReadOnlyList<FlagEffect> ComputeFlagEffects(IReadOnlyList<PickResult> picks)
    {
        var keys = picks
            .SelectMany(p => p.RiskFlags ?? [])
            .Distinct()
            .Order()
            .ToList();

        return keys
            .Select(key => new FlagEffect(
                key,
                Compute(picks.Where(p => p.RiskFlags?.Contains(key) == true)),
                Compute(picks.Where(p => p.RiskFlags?.Contains(key) != true))))
            .Where(effect => effect.Fired is not null)
            .OrderBy(effect => effect.Fired!.AvgReturn30d - (effect.NotFired?.AvgReturn30d ?? 0))
            .ToList();
    }

    internal static double Percentile(IReadOnlyList<double> sortedAscending, double fraction)
    {
        if (sortedAscending.Count == 0) return 0;
        var index = (int)Math.Floor((sortedAscending.Count - 1) * fraction);
        return sortedAscending[index];
    }

    private static double StandardDeviation(IReadOnlyList<double> values, double mean)
    {
        if (values.Count < 2) return 0;
        var variance = values.Sum(v => (v - mean) * (v - mean)) / (values.Count - 1);
        return Math.Sqrt(variance);
    }
}

/// <summary>Effect of a single risk check: picks where it fired vs picks where it did not.</summary>
internal sealed record FlagEffect(string Key, DownsideStats? Fired, DownsideStats? NotFired);
