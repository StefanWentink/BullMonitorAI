using BullMonitor.Common.Utilities;

namespace BullMonitor.Data.Analysis.Services.V2;

/// <summary>
/// Pure, stateless math primitives for the v2 scoring engine.
/// All outputs are in [0.0, 1.0] unless noted.  No I/O, no DI — call from anywhere.
/// </summary>
internal static class ScoringPrimitives
{
    // ── Generic normalization curves ──────────────────────────────────────────

    /// <summary>
    /// Standard sigmoid: S-curve centered at <paramref name="midpoint"/>.
    /// <paramref name="steepness"/> controls the transition slope.
    /// Output: [0.0, 1.0]. At <paramref name="midpoint"/> the output is 0.5.
    /// </summary>
    internal static double Sigmoid(double value, double midpoint, double steepness) =>
        1.0 / (1.0 + Math.Exp(-steepness * (value - midpoint)));

    /// <summary>
    /// Inverse sigmoid: high input values score LOW.
    /// Equivalent to <c>1 − Sigmoid(value, midpoint, steepness)</c>.
    /// </summary>
    internal static double InverseSigmoid(double value, double midpoint, double steepness) =>
        1.0 - Sigmoid(value, midpoint, steepness);

    /// <summary>
    /// Linear curve clamped to [0.0, 1.0].
    /// Values at or below <paramref name="min"/> → 0; at or above <paramref name="max"/> → 1.
    /// </summary>
    internal static double LinearCurve(double value, double min, double max) =>
        max <= min ? 0.5 : Math.Clamp((value - min) / (max - min), 0.0, 1.0);

    /// <summary>
    /// Inverse linear curve: low input values score HIGH.
    /// <c>1 − LinearCurve(value, min, max)</c>.
    /// </summary>
    internal static double InverseLinearCurve(double value, double min, double max) =>
        1.0 - LinearCurve(value, min, max);

    /// <summary>
    /// Step function: maps integer value to a discrete [0, 1] score using a max value.
    /// </summary>
    internal static double StepCurve(int value, int max) =>
        max <= 0 ? 0.0 : Math.Clamp((double)value / max, 0.0, 1.0);

    /// <summary>
    /// Score a ratio (0–1) directly. Just clamps to [0, 1].
    /// </summary>
    internal static double DirectRatio(double ratio) =>
        Math.Clamp(ratio, 0.0, 1.0);

    // ── Momentum primitives ──────────────────────────────────────────────────

    /// <summary>
    /// Computes delta between current and previous value, then normalizes via sigmoid
    /// centered at 0 (no change = 0.5). Positive delta → score &gt; 0.5; negative → &lt; 0.5.
    /// </summary>
    internal static double? Delta(double? current, double? previous, double steepness) =>
        current.HasValue && previous.HasValue
            ? Sigmoid(current.Value - previous.Value, 0, steepness)
            : null;

    /// <summary>
    /// OLS slope over a time series of values, normalized via sigmoid centered at 0.
    /// <paramref name="values"/> should be ordered oldest → newest.
    /// Returns null when fewer than <paramref name="minCount"/> values are available.
    /// </summary>
    internal static double? Velocity(IReadOnlyList<double> values, double steepness, int minCount = 3)
    {
        if (values.Count < minCount) return null;
        var slope = CalculationUtilities.OlsSlope(values);
        return Sigmoid(slope, 0, steepness);
    }

    /// <summary>
    /// Acceleration = velocity of velocity.  Requires a time series; splits into two halves
    /// and returns the slope difference normalized via sigmoid.
    /// </summary>
    internal static double? Acceleration(IReadOnlyList<double> values, double steepness, int minCount = 5)
    {
        if (values.Count < minCount) return null;
        var mid = values.Count / 2;
        var firstHalf = values.Take(mid).ToList();
        var secondHalf = values.Skip(mid).ToList();
        if (firstHalf.Count < 2 || secondHalf.Count < 2) return null;
        var slope1 = CalculationUtilities.OlsSlope(firstHalf);
        var slope2 = CalculationUtilities.OlsSlope(secondHalf);
        return Sigmoid(slope2 - slope1, 0, steepness);
    }

    /// <summary>
    /// Counts consecutive items from the end of <paramref name="values"/> where
    /// <paramref name="predicate"/> holds, normalized to [0, 1] using <paramref name="maxStreak"/>.
    /// </summary>
    internal static double Streak<T>(IReadOnlyList<T> values, Func<T, bool> predicate, int maxStreak)
    {
        int count = 0;
        for (int i = values.Count - 1; i >= 0; i--)
        {
            if (predicate(values[i])) count++;
            else break;
        }
        return StepCurve(count, maxStreak);
    }

    /// <summary>
    /// Burst detection: count of events in <paramref name="recentWindow"/> divided by
    /// average events in <paramref name="baselineWindow"/>, normalized via sigmoid.
    /// </summary>
    internal static double? Burst(int recentCount, int baselineCount, double baselineWindowRatio, double steepness)
    {
        if (baselineCount <= 0 && recentCount <= 0) return null;
        var expected = baselineCount * baselineWindowRatio;
        if (expected < 0.5) expected = 0.5; // avoid division by near-zero
        return Sigmoid(recentCount / expected, 1.0, steepness);
    }

    /// <summary>
    /// Binary reversal detection: was the condition NOT met at <paramref name="oldValue"/>
    /// and IS met at <paramref name="newValue"/>?
    /// </summary>
    internal static double Reversal(double? oldValue, double? newValue, double threshold) =>
        oldValue.HasValue && newValue.HasValue && oldValue.Value < threshold && newValue.Value >= threshold
            ? 1.0
            : 0.0;

    /// <summary>
    /// Percentile rank of <paramref name="value"/> within <paramref name="universe"/>.
    /// Returns null when <paramref name="universe"/> is empty.
    /// </summary>
    internal static double? PercentileRank(double value, IReadOnlyList<double> universe)
    {
        if (universe.Count == 0) return null;
        int below = universe.Count(v => v < value);
        return (double)below / universe.Count;
    }

    // ── Time-series helpers ──────────────────────────────────────────────────

    /// <summary>
    /// Extracts values from a time-ordered series at a specific lookback offset.
    /// Returns null if the series doesn't extend back far enough.
    /// </summary>
    internal static T? ValueAtOffset<T>(IReadOnlyList<T> descendingByDate, int offset) where T : class =>
        offset < descendingByDate.Count ? descendingByDate[offset] : null;

    /// <summary>
    /// Extracts a value from a time-ordered (descending) list at the given offset.
    /// </summary>
    internal static double? ValueAtOffset(IReadOnlyList<double> descendingByDate, int offset) =>
        offset < descendingByDate.Count ? descendingByDate[offset] : null;

    /// <summary>
    /// Safe division: returns null when denominator is zero or near-zero.
    /// </summary>
    internal static double? SafeDiv(double numerator, double denominator, double epsilon = 1e-10) =>
        Math.Abs(denominator) < epsilon ? null : numerator / denominator;

    /// <summary>
    /// Safe fraction growth: (current - previous) / |previous|, returns null if previous ≈ 0.
    /// </summary>
    internal static double? Growth(double? current, double? previous) =>
        current.HasValue && previous.HasValue && Math.Abs(previous.Value) > 1e-10
            ? (current.Value - previous.Value) / Math.Abs(previous.Value)
            : null;

    // ── Aggregation ──────────────────────────────────────────────────────────

    /// <summary>
    /// Weighted average with non-linear coverage penalty.
    /// When leaves are null they are excluded; the remaining leaves are re-weighted.
    /// Coverage penalty: <c>1 − missingFraction^1.5</c>.
    /// Returns null when no leaf has a value.
    /// </summary>
    internal static double? WeightedAverage(IReadOnlyList<(double? Value, double Weight)> leaves)
    {
        double totalWeight = 0, coveredWeight = 0, weightedSum = 0;

        foreach (var (value, weight) in leaves)
        {
            totalWeight += weight;
            if (value.HasValue)
            {
                coveredWeight += weight;
                weightedSum += weight * value.Value;
            }
        }

        if (coveredWeight < double.Epsilon) return null;

        var missingFraction = (totalWeight - coveredWeight) / totalWeight;
        return weightedSum / coveredWeight * (1.0 - Math.Pow(missingFraction, 1.5));
    }

    /// <summary>
    /// Weighted geometric mean with coverage penalty. Used for overall score aggregation.
    /// Penalizes imbalance: a broken pillar cannot be hidden by strong scores elsewhere.
    /// </summary>
    internal static double? WeightedGeometricMean(IReadOnlyList<(double? Value, double Weight)> items)
    {
        double totalWeight = 0, coveredWeight = 0, weightedLogSum = 0;

        foreach (var (value, weight) in items)
        {
            totalWeight += weight;
            if (value.HasValue)
            {
                coveredWeight += weight;
                weightedLogSum += weight * Math.Log(Math.Max(0.01, value.Value));
            }
        }

        if (coveredWeight < double.Epsilon) return null;

        var missingFraction = (totalWeight - coveredWeight) / totalWeight;
        var geometricMean = Math.Exp(weightedLogSum / coveredWeight);
        return geometricMean * (1.0 - Math.Pow(missingFraction, 2.0));
    }

    // ── Score Stretch ────────────────────────────────────────────────────────

    /// <summary>
    /// Non-linear stretch that expands the compressed ~40–65 range into a discriminating ~20–85 range.
    /// <para>
    /// Uses a piecewise power curve anchored at 0, 50, and 100:
    /// <list type="bullet">
    ///   <item>Below 50 → compressed (gamma &gt; 1): mediocre signals score lower</item>
    ///   <item>Above 50 → expanded  (gamma &lt; 1): strong signals score higher</item>
    /// </list>
    /// </para>
    /// <para>Examples (gammaAbove=0.55, gammaBelow=1.35):
    /// 40→33, 45→42, 50→50, 55→61, 60→70, 65→79, 70→86, 75→91.</para>
    /// <para>gammaAbove reduced 0.62→0.55: stronger upward stretch for above-median stocks,
    /// widening discriminating range from ~50–89 to ~50–91 and improving tie-break resolution.</para>
    /// </summary>
    internal static double StretchScore(double score100, double gammaAbove = 0.55, double gammaBelow = 1.35)
    {
        if (score100 <= 0) return 0;
        if (score100 >= 100) return 100;

        if (score100 >= 50)
        {
            // Map [50, 100] → [0, 1], apply power, map back to [50, 100]
            double normalized = (score100 - 50.0) / 50.0;
            return 50.0 + 50.0 * Math.Pow(normalized, gammaAbove);
        }
        else
        {
            // Map [0, 50] → [0, 1], apply inverse power, map back to [0, 50]
            double normalized = score100 / 50.0;
            return 50.0 * Math.Pow(normalized, gammaBelow);
        }
    }
}
