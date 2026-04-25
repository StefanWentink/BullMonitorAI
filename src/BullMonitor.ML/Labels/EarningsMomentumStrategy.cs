using BullMonitor.ML.Data;
using BullMonitor.ML.Features;

namespace BullMonitor.ML.Labels;

/// <summary>
/// Pre-earnings price-momentum model.
/// Applies only to rows where an earnings report is expected within <paramref name="maxDaysUntilEarnings"/> days.
/// Labels a row positive when the stock returned ≥<paramref name="threshold"/> in the 28 days after snapshot.
///
/// The key hypothesis: the <paramref name="lookbackDays"/>-day price move BEFORE an earnings event
/// (absolute + relative to SPY/sector) is a strong predictor of the post-earnings 28-day return.
/// Two variants are trained:
///   • lookbackDays=14 → <see cref="FeatureColumns.EarningsMomentum14D"/> (short momentum window)
///   • lookbackDays=28 → <see cref="FeatureColumns.EarningsMomentum28D"/> (medium momentum window)
///
/// Phase-2 (optional): add 90-day and 180-day forward labels once PriceAt90Days/PriceAt180Days
/// are added to <see cref="MlRawTrainingRow"/> — would cover full quarterly/semi-annual cycles.
/// </summary>
public sealed class EarningsMomentumStrategy(
    double threshold = 0.12,
    int lookbackDays = 14,
    int maxDaysUntilEarnings = 21,
    decimal minPrice = 5m) : ILabelStrategy
{
    public string ModelName =>
        $"earnings_momentum_{lookbackDays}d_{(int)Math.Round(threshold * 100):D2}pct";

    public string Description =>
        $"Pre-earnings momentum: predicts ≥{threshold:P0} return in 28 days " +
        $"for rows ≤{maxDaysUntilEarnings}d before earnings. " +
        $"Key signal: {lookbackDays}-day price change vs market and sector.";

    public string PositiveLabelDescription =>
        $"Stock returned ≥{threshold:P0} in the 28 days after a pre-earnings momentum snapshot.";

    public int TrainingWindowDays => 1825; // 5Y — earnings events are sparse; full cycles required
    public DateOnly DataAvailableFrom => new(2020, 1, 1);

    public string[]? FeatureColumns => lookbackDays <= 14
        ? Features.FeatureColumns.EarningsMomentum14D
        : Features.FeatureColumns.EarningsMomentum28D;

    public bool Applies(MlRawTrainingRow row)
    {
        if (row.PriceAtSnapshot is null || row.PriceAtSnapshot.Value < minPrice
            || row.PriceAt28Days is null) return false;

        var daysUntil = row.Earnings.NextExpectedDate.HasValue
            ? (row.Earnings.NextExpectedDate.Value.DayNumber - row.SnapshotDate.DayNumber)
            : int.MaxValue;

        return daysUntil >= 0 && daysUntil <= maxDaysUntilEarnings;
    }

    public void AssignLabels(IReadOnlyList<(MlRawTrainingRow Raw, MlFeatureVector Features)> batch)
    {
        foreach (var (raw, features) in batch)
        {
            if (raw.PriceAtSnapshot is null or <= 0m || raw.PriceAt28Days is null)
            {
                features.IsTopQuintileRiser28D = false;
                continue;
            }

            var ret = (double)(raw.PriceAt28Days.Value - raw.PriceAtSnapshot.Value)
                    / (double)raw.PriceAtSnapshot.Value;
            features.IsTopQuintileRiser28D = ret >= threshold;
        }
    }
}
