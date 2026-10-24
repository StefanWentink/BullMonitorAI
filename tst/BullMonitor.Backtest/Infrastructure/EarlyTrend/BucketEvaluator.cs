namespace BullMonitor.Backtest.Infrastructure.EarlyTrend;

/// <summary>
/// Counts predicted decile versus actual decile / absolute bucket per period (0 = train, 1 = test).
/// </summary>
internal sealed class VariantEvaluation(string Name, int Outcome, long[,,] Matrix, long[,,] Absolute, double[,] Sums)
{
    internal string Name { get; } = Name;
    internal int Outcome { get; } = Outcome;
    internal long[,,] Matrix { get; } = Matrix;
    internal long[,,] Absolute { get; } = Absolute;

    internal long Count(int period) => Sum(period, _ => true);

    internal double Exact(int period) => Share(period, diff => diff == 0);

    internal double WithinOne(int period) => Share(period, diff => diff <= 1);

    internal double Far(int period) => Share(period, diff => diff >= 3);

    /// <summary>Mean raw outcome of the highest predicted decile minus the lowest predicted decile.</summary>
    internal double Lift(int period)
    {
        var top = DecileMean(period, BucketEvaluator.Deciles - 1);
        var bottom = DecileMean(period, 0);
        return top - bottom;
    }

    internal double Spearman(int period)
    {
        var n = (double)Count(period);
        if (n < 100)
        {
            return double.NaN;
        }

        double sumP = 0, sumA = 0;
        for (var p = 0; p < BucketEvaluator.Deciles; p++)
        {
            for (var a = 0; a < BucketEvaluator.Deciles; a++)
            {
                var count = Matrix[period, p, a];
                sumP += p * count;
                sumA += a * count;
            }
        }

        double meanP = sumP / n, meanA = sumA / n, cov = 0, varP = 0, varA = 0;
        for (var p = 0; p < BucketEvaluator.Deciles; p++)
        {
            for (var a = 0; a < BucketEvaluator.Deciles; a++)
            {
                var count = Matrix[period, p, a];
                cov += count * (p - meanP) * (a - meanA);
                varP += count * (p - meanP) * (p - meanP);
                varA += count * (a - meanA) * (a - meanA);
            }
        }

        return cov / Math.Sqrt(varP * varA);
    }

    private double DecileMean(int period, int decile)
    {
        long count = 0;
        for (var a = 0; a < BucketEvaluator.Deciles; a++)
        {
            count += Matrix[period, decile, a];
        }

        return count == 0 ? double.NaN : Sums[period, decile] / count;
    }

    private double Share(int period, Func<int, bool> predicate)
    {
        var total = Count(period);
        return total == 0 ? double.NaN : (double)Sum(period, predicate) / total;
    }

    private long Sum(int period, Func<int, bool> predicate)
    {
        long sum = 0;
        for (var p = 0; p < BucketEvaluator.Deciles; p++)
        {
            for (var a = 0; a < BucketEvaluator.Deciles; a++)
            {
                if (predicate(Math.Abs(p - a)))
                {
                    sum += Matrix[period, p, a];
                }
            }
        }

        return sum;
    }
}

/// <summary>
/// Evaluates predictions against outcomes using equal-sized groups per Monday.
/// In volatility-neutral mode each Monday is first split into five Vol60 quintiles and both the predicted and the
/// actual deciles are determined inside those quintiles, so a variant cannot score by merely selecting volatile stocks.
/// </summary>
internal sealed class BucketEvaluator
{
    internal const int Deciles = 10;
    internal const byte Missing = 255;
    private const int MinimumGroupSize = 30;
    private const int VolatilityGroups = 5;

    private static readonly int TestStartDay = new DateOnly(2025, 1, 1).DayNumber;

    private readonly ObservationSet _set;
    private readonly int[] _order;
    private readonly (int Start, int Length)[] _groups;
    private readonly byte[][] _actualDecile = new byte[EarlyTrendOutcomes.Count][];
    private readonly byte[][] _actualAbsolute = new byte[EarlyTrendOutcomes.Count][];
    private readonly byte[] _period;

    internal BucketEvaluator(ObservationSet set, bool volatilityNeutral)
    {
        _set = set;
        VolatilityNeutral = volatilityNeutral;
        (_order, _groups) = volatilityNeutral ? BuildNeutralPartition(set) : BuildPlainPartition(set);

        _period = new byte[set.Count];
        for (var row = 0; row < set.Count; row++)
        {
            _period[row] = set.DayNumbers[row] >= TestStartDay ? (byte)1 : (byte)0;
        }

        Parallel.For(0, EarlyTrendOutcomes.Count, outcome =>
        {
            _actualDecile[outcome] = AssignDeciles(set.Outcomes, EarlyTrendOutcomes.Count, outcome);
            var absolute = new byte[set.Count];
            for (var row = 0; row < set.Count; row++)
            {
                var value = set.Outcomes[(row * EarlyTrendOutcomes.Count) + outcome];
                absolute[row] = float.IsNaN(value) ? Missing : (byte)EarlyTrendOutcomes.AbsoluteBucket(outcome, value);
            }

            _actualAbsolute[outcome] = absolute;
        });
    }

    internal bool VolatilityNeutral { get; }

    internal byte[] AssignDeciles(float[] source, int stride, int offset)
    {
        var result = new byte[_set.Count];

        Parallel.ForEach(_groups, group =>
        {
            var keys = new float[group.Length];
            var index = new int[group.Length];
            var valid = 0;

            for (var position = group.Start; position < group.Start + group.Length; position++)
            {
                var row = _order[position];
                var value = source[(row * stride) + offset];
                if (float.IsNaN(value))
                {
                    result[row] = Missing;
                    continue;
                }

                keys[valid] = value;
                index[valid] = row;
                valid++;
            }

            if (valid < MinimumGroupSize)
            {
                for (var k = 0; k < valid; k++)
                {
                    result[index[k]] = Missing;
                }

                return;
            }

            Array.Sort(keys, index, 0, valid);

            var start = 0;
            while (start < valid)
            {
                var end = start;
                while (end + 1 < valid && keys[end + 1] == keys[start])
                {
                    end++;
                }

                var percentile = ((start + end) / 2.0) / (valid - 1);
                var decile = (byte)Math.Min(Deciles - 1, (int)(percentile * Deciles));
                for (var k = start; k <= end; k++)
                {
                    result[index[k]] = decile;
                }

                start = end + 1;
            }
        });

        return result;
    }

    internal VariantEvaluation Evaluate(string name, byte[] predicted, int outcome)
    {
        var matrix = new long[2, Deciles, Deciles];
        var absolute = new long[2, Deciles, EarlyTrendOutcomes.AbsoluteBucketCount(outcome)];
        var sums = new double[2, Deciles];
        var actual = _actualDecile[outcome];
        var actualAbsolute = _actualAbsolute[outcome];

        for (var row = 0; row < predicted.Length; row++)
        {
            var p = predicted[row];
            var a = actual[row];
            if (p == Missing || a == Missing)
            {
                continue;
            }

            var period = _period[row];
            matrix[period, p, a]++;
            absolute[period, p, actualAbsolute[row]]++;
            sums[period, p] += _set.Outcomes[(row * EarlyTrendOutcomes.Count) + outcome];
        }

        return new VariantEvaluation(name, outcome, matrix, absolute, sums);
    }

    /// <summary>P10 / P50 / P90 of the raw outcome per predicted decile.</summary>
    internal (float P10, float P50, float P90, int Count)[] Quantiles(byte[] predicted, int outcome, int period)
    {
        var lists = new List<float>[Deciles];
        for (var d = 0; d < Deciles; d++)
        {
            lists[d] = [];
        }

        for (var row = 0; row < predicted.Length; row++)
        {
            if (predicted[row] == Missing || _actualDecile[outcome][row] == Missing || _period[row] != period)
            {
                continue;
            }

            lists[predicted[row]].Add(_set.Outcomes[(row * EarlyTrendOutcomes.Count) + outcome]);
        }

        var result = new (float, float, float, int)[Deciles];
        for (var d = 0; d < Deciles; d++)
        {
            var values = lists[d];
            if (values.Count == 0)
            {
                result[d] = (float.NaN, float.NaN, float.NaN, 0);
                continue;
            }

            values.Sort();
            result[d] = (Pick(values, 0.10), Pick(values, 0.50), Pick(values, 0.90), values.Count);
        }

        return result;
    }

    /// <summary>Spearman-like Rho (Pearson on deciles) and top-minus-bottom lift of the raw outcome per calendar year.</summary>
    internal SortedDictionary<int, (double Rho, double Lift, long Count)> ByYear(byte[] predicted, int outcome)
    {
        var accumulators = new Dictionary<int, double[]>();
        var actual = _actualDecile[outcome];

        for (var row = 0; row < predicted.Length; row++)
        {
            if (predicted[row] == Missing || actual[row] == Missing)
            {
                continue;
            }

            var year = DateOnly.FromDayNumber(_set.DayNumbers[row]).Year;
            if (!accumulators.TryGetValue(year, out var a))
            {
                a = new double[10];
                accumulators[year] = a;
            }

            double p = predicted[row], q = actual[row], value = _set.Outcomes[(row * EarlyTrendOutcomes.Count) + outcome];
            a[0]++;
            a[1] += p;
            a[2] += q;
            a[3] += p * p;
            a[4] += q * q;
            a[5] += p * q;

            if (predicted[row] == Deciles - 1)
            {
                a[6] += value;
                a[7]++;
            }
            else if (predicted[row] == 0)
            {
                a[8] += value;
                a[9]++;
            }
        }

        var result = new SortedDictionary<int, (double, double, long)>();
        foreach (var (year, a) in accumulators)
        {
            var n = a[0];
            var cov = a[5] - (a[1] * a[2] / n);
            var varP = a[3] - (a[1] * a[1] / n);
            var varQ = a[4] - (a[2] * a[2] / n);
            var rho = n > 100 && varP > 0 && varQ > 0 ? cov / Math.Sqrt(varP * varQ) : double.NaN;
            var lift = a[7] > 0 && a[9] > 0 ? (a[6] / a[7]) - (a[8] / a[9]) : double.NaN;
            result[year] = (rho, lift, (long)n);
        }

        return result;
    }

    private static float Pick(List<float> sorted, double quantile)
        => sorted[Math.Min(sorted.Count - 1, (int)(quantile * sorted.Count))];

    private static (int[] Order, (int Start, int Length)[] Groups) BuildPlainPartition(ObservationSet set)
        => (Enumerable.Range(0, set.Count).ToArray(), set.Groups);

    private static (int[] Order, (int Start, int Length)[] Groups) BuildNeutralPartition(ObservationSet set)
    {
        var order = new int[set.Count];
        var groups = new List<(int, int)>();

        foreach (var (start, length) in set.Groups)
        {
            var keys = new float[length];
            var rows = new int[length];
            for (var k = 0; k < length; k++)
            {
                rows[k] = start + k;
                keys[k] = set.Features[((start + k) * EarlyTrendFeatures.Count) + EarlyTrendFeatures.Vol60];
            }

            Array.Sort(keys, rows);
            Array.Copy(rows, 0, order, start, length);

            for (var g = 0; g < VolatilityGroups; g++)
            {
                var from = length * g / VolatilityGroups;
                var to = length * (g + 1) / VolatilityGroups;
                groups.Add((start + from, to - from));
            }
        }

        return (order, [.. groups]);
    }
}
