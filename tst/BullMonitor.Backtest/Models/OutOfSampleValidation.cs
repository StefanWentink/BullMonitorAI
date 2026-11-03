namespace BullMonitor.Backtest.Models;

/// <summary>Honest-claim check of a scenario: non-overlapping windows, costs and significance (E-31).</summary>
internal sealed record ValidationRow(
    string Label,
    int Weeks,
    double AvgExcess30d,
    double? MinAcrossOffsets,
    double? MaxAcrossOffsets,
    double AvgExcess30dAfterCosts,
    double? TStatistic,
    double WeeklyWinRate);

internal static class OutOfSampleValidation
{
    /// <summary>Weekly picks are held 30 days, so consecutive weeks overlap; every 5th week does not.</summary>
    internal const int NonOverlappingStep = 5;

    /// <summary>Assumed round-trip cost (spread + slippage) charged once per 30d holding period.</summary>
    internal const double RoundTripCost = 0.003;

    internal static IReadOnlyList<ValidationRow> Run(IReadOnlyList<WeekResult> weeks)
    {
        var series = weeks
            .OrderBy(w => w.ReferenceDate)
            .Select(w => w.Picks.Where(p => p.ExcessReturn30d.HasValue).Select(p => p.ExcessReturn30d!.Value).ToList())
            .Where(excess => excess.Count > 0)
            .Select(excess => excess.Average())
            .ToList();

        if (series.Count == 0)
            return [];

        var rows = new List<ValidationRow> { Row("All weeks (overlapping)", series, null, null) };

        var offsets = Enumerable.Range(0, NonOverlappingStep)
            .Select(offset => series.Where((_, index) => index % NonOverlappingStep == offset).ToList())
            .Where(s => s.Count > 0)
            .ToList();

        if (offsets.Count > 0)
        {
            var means = offsets.Select(s => s.Average()).ToList();
            var tStats = offsets.Select(TStatistic).OfType<double>().ToList();
            var wins = offsets.Sum(s => s.Count(e => e > 0)) / (double)offsets.Sum(s => s.Count);
            var mean = means.Average();

            rows.Add(new ValidationRow(
                $"Non-overlapping (every {NonOverlappingStep}th week, average of {offsets.Count} offsets)",
                (int)Math.Round(offsets.Average(s => s.Count)),
                mean,
                means.Min(),
                means.Max(),
                mean - RoundTripCost,
                tStats.Count > 0 ? tStats.Average() : null,
                wins));
        }

        return rows;
    }

    private static ValidationRow Row(string label, IReadOnlyList<double> weeklyExcess, double? min, double? max)
    {
        var mean = weeklyExcess.Average();

        return new ValidationRow(
            label,
            weeklyExcess.Count,
            mean,
            min,
            max,
            mean - RoundTripCost,
            TStatistic(weeklyExcess),
            weeklyExcess.Count(e => e > 0) / (double)weeklyExcess.Count);
    }

    private static double? TStatistic(IReadOnlyList<double> values)
    {
        if (values.Count < 3)
            return null;

        var mean = values.Average();
        var variance = values.Sum(v => (v - mean) * (v - mean)) / (values.Count - 1);

        return variance <= 0 ? null : mean / Math.Sqrt(variance / values.Count);
    }
}
