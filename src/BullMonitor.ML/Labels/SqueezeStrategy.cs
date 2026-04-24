using BullMonitor.ML.Data;
using BullMonitor.ML.Features;

namespace BullMonitor.ML.Labels;

/// <summary>
/// Short-squeeze candidate model: only rows where FINRA short interest implies meaningful squeeze risk
/// (DaysToCover ≥ <paramref name="minDaysToCover"/>).
/// Labels positive when the stock returned ≥<paramref name="threshold"/> within 14 days.
/// Uses the <see cref="FeatureColumns.Squeeze"/> subset — short interest dynamics,
/// options pressure, and price/volume acceleration.
/// </summary>
public sealed class SqueezeStrategy(
    double threshold = 0.15,
    decimal minDaysToCover = 3m,
    decimal minPrice = 3m) : ILabelStrategy
{
    public string ModelName => $"squeeze_14d_{(int)Math.Round(threshold * 100):D2}pct";

    public string Description =>
        $"Short-squeeze candidate: predicts ≥{threshold:P0} return within 14 days " +
        $"for stocks with DaysToCover ≥ {minDaysToCover}. " +
        "Feature set: FINRA short interest dynamics, options pressure, volume/price acceleration.";

    public string PositiveLabelDescription =>
        $"Stock with significant short position returned ≥{threshold:P0} within 14 days (squeeze or catalyst).";

    public int TrainingWindowDays => 1825; // 5Y — short squeeze events are rare per stock
    public DateOnly DataAvailableFrom => new(2020, 1, 1);

    public string[]? FeatureColumns => Features.FeatureColumns.Squeeze;

    public bool Applies(MlRawTrainingRow row)
    {
        if (row.PriceAtSnapshot is null || row.PriceAtSnapshot.Value < minPrice
            || row.PriceAt14Days is null) return false;
        var dtc = row.ShortInterestHistory.Count > 0 ? row.ShortInterestHistory[0].DaysToCover : null;
        return dtc >= minDaysToCover;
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
