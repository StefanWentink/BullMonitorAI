using BullMonitor.ML.Data;
using BullMonitor.ML.Features;

namespace BullMonitor.ML.Labels;

/// <summary>
/// Earnings-catalyst model: only rows where an earnings report is expected within <paramref name="maxDaysUntilEarnings"/> days.
/// Labels a row positive when the stock returned ≥<paramref name="threshold"/> within 14 days (covering the print).
/// Uses the <see cref="FeatureColumns.EarningsCatalyst"/> subset — analyst quality,
/// earnings history, and pre-earnings options positioning.
/// </summary>
public sealed class EarningsCatalystStrategy(
    double threshold = 0.08,
    int maxDaysUntilEarnings = 21,
    decimal minPrice = 5m) : ILabelStrategy
{
    public string ModelName => $"earnings_catalyst_{(int)Math.Round(threshold * 100):D2}pct";

    public string Description =>
        $"Earnings catalyst: predicts ≥{threshold:P0} return within 14 days, " +
        $"only for rows where earnings are expected within {maxDaysUntilEarnings} days. " +
        "Feature set: analyst quality, beat streak, pre-earnings options sentiment.";

    public string PositiveLabelDescription =>
        $"Stock returned ≥{threshold:P0} within 14 days of an expected earnings report.";

    public int TrainingWindowDays => 1825; // 5Y — earnings events are sparse; need full cycles
    public DateOnly DataAvailableFrom => new(2020, 1, 1);

    public string[]? FeatureColumns => Features.FeatureColumns.EarningsCatalyst;

    public bool Applies(MlRawTrainingRow row)
    {
        if (row.PriceAtSnapshot is null || row.PriceAtSnapshot.Value < minPrice
            || row.PriceAt14Days is null) return false;
        var daysUntil = row.Earnings.NextExpectedDate.HasValue
            ? (row.Earnings.NextExpectedDate.Value.DayNumber - row.SnapshotDate.DayNumber)
            : int.MaxValue;
        return daysUntil >= 0 && daysUntil <= maxDaysUntilEarnings;
    }

    public void AssignLabels(IReadOnlyList<(MlRawTrainingRow Raw, MlFeatureVector Features)> batch)
    {
        foreach (var (raw, features) in batch)
        {
            if (raw.PriceAtSnapshot is null or <= 0m || raw.PriceAt14Days is null)
            {
                features.IsTopQuintileRiser28D = false;
                continue;
            }

            var ret = (double)(raw.PriceAt14Days.Value - raw.PriceAtSnapshot.Value)
                    / (double)raw.PriceAtSnapshot.Value;
            features.IsTopQuintileRiser28D = ret >= threshold;
        }
    }
}
