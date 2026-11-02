using BullMonitor.Data.Analysis.Services;

namespace BullMonitor.Backtest.Models;

/// <summary>
/// One threshold variant of the risk gate, evaluated on the picks of a finished scenario.
/// Spread = average 30d return of allowed picks minus avoided picks (higher = gate separates better).
/// </summary>
internal sealed record RiskSweepRow(
    string Variant,
    DownsideStats? Allowed,
    DownsideStats? Avoided,
    double? Spread,
    double? SpreadFirstHalf,
    double? SpreadSecondHalf);

/// <summary>
/// Re-labels already-scored picks with alternative risk-gate thresholds. The gate never changes
/// the ranking, so no rescoring is needed: every variant is evaluated in memory.
/// </summary>
internal static class RiskSweep
{
    internal static IReadOnlyList<RiskSweepRow> Run(IReadOnlyList<WeekResult> weeks)
    {
        var ordered = weeks.OrderBy(w => w.ReferenceDate).ToList();
        var half = ordered.Count / 2;
        var allPicks = ordered.SelectMany(w => w.Picks).ToList();
        var firstHalf = ordered.Take(half).SelectMany(w => w.Picks).ToList();
        var secondHalf = ordered.Skip(half).SelectMany(w => w.Picks).ToList();

        return Variants()
            .SelectMany(variant => ExcludeLevels.Select(excludeFrom =>
            {
                var (allowed, avoided) = Split(allPicks, variant.Options, excludeFrom, variant.Weights);
                var allowedStats = DownsideMetrics.Compute(allowed);
                var avoidedStats = DownsideMetrics.Compute(avoided);

                return new RiskSweepRow(
                    $"{variant.Name} [exclude level {excludeFrom}+]",
                    allowedStats,
                    avoidedStats,
                    SpreadOf(allowedStats, avoidedStats),
                    SpreadOf(firstHalf, variant.Options, excludeFrom, variant.Weights),
                    SpreadOf(secondHalf, variant.Options, excludeFrom, variant.Weights));
            }))
            .ToList();
    }

    /// <summary>Levels from which a pick counts as excluded: 4 = Avoid only, 2 = anything flagged.</summary>
    private static readonly int[] ExcludeLevels = [DownsideMetrics.AvoidLevel, 2];

    private static double? SpreadOf(
        IReadOnlyList<PickResult> picks,
        RiskGateOptions options,
        int excludeFrom,
        IReadOnlyDictionary<string, double>? weights)
    {
        var (allowed, avoided) = Split(picks, options, excludeFrom, weights);
        return SpreadOf(DownsideMetrics.Compute(allowed), DownsideMetrics.Compute(avoided));
    }

    private static double? SpreadOf(DownsideStats? allowed, DownsideStats? avoided) =>
        allowed is null || avoided is null ? null : allowed.AvgReturn30d - avoided.AvgReturn30d;

    private static (List<PickResult> Allowed, List<PickResult> Avoided) Split(
        IEnumerable<PickResult> picks,
        RiskGateOptions options,
        int excludeFrom,
        IReadOnlyDictionary<string, double>? weights)
    {
        var allowed = new List<PickResult>();
        var avoided = new List<PickResult>();

        foreach (var pick in picks)
        {
            var level = pick.RiskInput is null ? 1 : LevelOf(pick.RiskInput, options, weights);

            (level >= excludeFrom ? avoided : allowed).Add(pick);
        }

        return (allowed, avoided);
    }

    /// <summary>Experimental: scales each flag's intensity by its weight and re-buckets without verdict clamps.</summary>
    private static int LevelOf(RiskGateInput input, RiskGateOptions options, IReadOnlyDictionary<string, double>? weights)
    {
        var assessment = RiskGateEvaluator.Evaluate(input, options);
        if (weights is null || assessment.Flags.Count == 0)
            return assessment.Level;

        var overall = Math.Min(
            1.0,
            assessment.Flags.Max(f => f.Intensity * weights.GetValueOrDefault(f.Key, 1.0))
            + 0.05 * (assessment.Flags.Count - 1));

        return Math.Clamp((int)(overall * 5) + 1, 1, 5);
    }

    private static readonly IReadOnlyDictionary<string, double> StrongPairWeights = new Dictionary<string, double>
    {
        ["Market"] = 1.0, ["Swings"] = 1.0, ["Earnings"] = 0.6, ["Size"] = 0.6, ["Liquidity"] = 0.6, ["Trend"] = 0.6,
    };

    private static readonly IReadOnlyDictionary<string, double> StrongPairOnlyWeights = new Dictionary<string, double>
    {
        ["Market"] = 1.0, ["Swings"] = 1.0, ["Earnings"] = 0.3, ["Size"] = 0.3, ["Liquidity"] = 0.3, ["Trend"] = 0.3,
    };

    private static IEnumerable<(string Name, RiskGateOptions Options, IReadOnlyDictionary<string, double>? Weights)> Variants()
    {
        foreach (var (name, options) in ThresholdVariants())
            yield return (name, options, null);

        yield return ("Experimental weights: Beta+Swings 1.0, others 0.6", new RiskGateOptions(), StrongPairWeights);
        yield return ("Experimental weights: Beta+Swings 1.0, others 0.3", new RiskGateOptions(), StrongPairOnlyWeights);
    }

    private static IEnumerable<(string Name, RiskGateOptions Options)> ThresholdVariants()
    {
        var current = new RiskGateOptions();

        yield return ("Current thresholds", current);

        foreach (var caution in new[] { 1.2, 1.8 })
            yield return ($"Beta caution {caution:0.0} (current 1.5)", current with { BetaCaution = caution });
        foreach (var avoid in new[] { 1.5, 2.5 })
            yield return ($"Beta avoid {avoid:0.0} (current 2.0)", current with { BetaAvoid = avoid });

        foreach (var caution in new[] { 0.03, 0.05 })
            yield return ($"Swing caution {caution:P0} (current 4%)", current with { DailySwingCaution = caution });
        foreach (var avoid in new[] { 0.05, 0.08 })
            yield return ($"Swing avoid {avoid:P0} (current 6%)", current with { DailySwingAvoid = avoid });

        foreach (var caution in new[] { 7, 21 })
            yield return ($"Earnings caution {caution}d (current 14d)", current with { EarningsCautionDays = caution });
        foreach (var avoid in new[] { 1, 5 })
            yield return ($"Earnings avoid {avoid}d (current 3d)", current with { EarningsAvoidDays = avoid });

        foreach (var caution in new[] { 1_000_000_000m, 3_000_000_000m })
            yield return ($"Size caution ${caution / 1_000_000_000m:0}B (current $2B)", current with { MarketCapCaution = caution });
        foreach (var avoid in new[] { 150_000_000m, 500_000_000m })
            yield return ($"Size avoid ${avoid / 1_000_000m:0}M (current $300M)", current with { MarketCapAvoid = avoid });

        foreach (var caution in new[] { 2_000_000m, 10_000_000m })
            yield return ($"Liquidity caution ${caution / 1_000_000m:0}M/day (current $5M)", current with { DailyTradedValueCaution = caution });

        foreach (var avoid in new[] { -0.05, -0.10, -0.25 })
            yield return ($"Trend avoid {avoid:P0} vs 200d (current -15%)", current with { BelowTrendAvoid = avoid });
        foreach (var caution in new[] { -0.05, 0.05 })
            yield return ($"Trend caution {caution:P0} vs 200d (current 0%)", current with { BelowTrendCaution = caution });
    }
}
