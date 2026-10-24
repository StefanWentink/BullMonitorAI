namespace BullMonitor.Backtest.Infrastructure.EarlyTrend;

/// <summary>
/// Flat, day-sorted observation matrix: one row per (stock, Monday). NaN marks missing values.
/// </summary>
internal sealed class ObservationSet
{
    private const int FeatureCount = EarlyTrendFeatures.Count;

    internal ObservationSet(int[] stockIds, int[] dayNumbers, float[] features, float[] outcomes)
    {
        StockIds = stockIds;
        DayNumbers = dayNumbers;
        Features = features;
        Outcomes = outcomes;
        Groups = BuildGroups(dayNumbers);
    }

    internal int[] StockIds { get; }
    internal int[] DayNumbers { get; }
    internal float[] Features { get; }
    internal float[] Outcomes { get; }

    /// <summary>Per-Monday cross-sectional percentile ranks (0..1) per feature. Call <see cref="EnsureRanks"/> first.</summary>
    internal float[]? Ranks { get; private set; }

    internal (int Start, int Length)[] Groups { get; }

    internal int Count => StockIds.Length;

    internal void EnsureRanks()
    {
        if (Ranks is not null)
        {
            return;
        }

        var ranks = new float[Features.Length];

        Parallel.ForEach(Groups, group =>
        {
            var keys = new float[group.Length];
            var index = new int[group.Length];

            for (var feature = 0; feature < FeatureCount; feature++)
            {
                var valid = 0;
                for (var row = group.Start; row < group.Start + group.Length; row++)
                {
                    var value = Features[(row * FeatureCount) + feature];
                    if (float.IsNaN(value))
                    {
                        ranks[(row * FeatureCount) + feature] = float.NaN;
                        continue;
                    }

                    keys[valid] = value;
                    index[valid] = row;
                    valid++;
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

                    var rank = valid > 1 ? ((start + end) / 2.0f) / (valid - 1) : 0.5f;
                    for (var k = start; k <= end; k++)
                    {
                        ranks[(index[k] * FeatureCount) + feature] = rank;
                    }

                    start = end + 1;
                }
            }
        });

        Ranks = ranks;
    }

    private static (int Start, int Length)[] BuildGroups(int[] dayNumbers)
    {
        var groups = new List<(int, int)>();
        var start = 0;
        for (var i = 1; i <= dayNumbers.Length; i++)
        {
            if (i == dayNumbers.Length || dayNumbers[i] != dayNumbers[start])
            {
                groups.Add((start, i - start));
                start = i;
            }
        }

        return [.. groups];
    }
}
