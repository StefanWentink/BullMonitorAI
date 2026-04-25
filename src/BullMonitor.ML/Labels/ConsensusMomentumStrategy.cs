using BullMonitor.ML.Data;
using BullMonitor.ML.Features;

namespace BullMonitor.ML.Labels;

/// <summary>
/// Consensus-momentum model.
/// Applies to rows where consensus data exists at both snapshot-date and <paramref name="lookbackDays"/> ago,
/// enabling the model to measure analyst sentiment velocity.
/// Labels a row positive when the stock returned ≥<paramref name="threshold"/> in the 28 days after snapshot.
///
/// The key hypothesis: a sustained shift in analyst consensus over a 14-day or 28-day window
/// (buy% delta, price-target revision rate, smart-money divergence) precedes above-average returns.
/// Two variants are trained:
///   • lookbackDays=14 → <see cref="FeatureColumns.ConsensusMomentum14D"/> (short analyst shift)
///   • lookbackDays=28 → <see cref="FeatureColumns.ConsensusMomentum28D"/> (medium analyst shift)
///
/// Phase-2 (optional): add 90-day and 180-day forward labels once PriceAt90Days/PriceAt180Days
/// are added to <see cref="MlRawTrainingRow"/> — would cover full quarter/semi-annual cycles.
/// </summary>
public sealed class ConsensusMomentumStrategy(
    double threshold = 0.12,
    int lookbackDays = 14,
    decimal minPrice = 5m) : ILabelStrategy
{
    public string ModelName =>
        $"consensus_momentum_{lookbackDays}d_{(int)Math.Round(threshold * 100):D2}pct";

    public string Description =>
        $"Consensus momentum: predicts ≥{threshold:P0} return in 28 days " +
        $"using {lookbackDays}-day analyst sentiment shift as the primary signal.";

    public string PositiveLabelDescription =>
        $"Stock returned ≥{threshold:P0} in the 28 days after a consensus-momentum snapshot.";

    public int TrainingWindowDays => 1825; // 5Y — consensus changes need multiple market cycles
    public DateOnly DataAvailableFrom => new(2020, 1, 1);

    public string[]? FeatureColumns => lookbackDays <= 14
        ? Features.FeatureColumns.ConsensusMomentum14D
        : Features.FeatureColumns.ConsensusMomentum28D;

    public bool Applies(MlRawTrainingRow row)
    {
        if (row.PriceAtSnapshot is null || row.PriceAtSnapshot.Value < minPrice
            || row.PriceAt28Days is null) return false;

        // Need consensus snapshot at both the reference date and the lookback date.
        if (row.ConsensusNow is null) return false;

        return lookbackDays <= 14
            ? row.ConsensusMinus14D is not null
            : row.ConsensusMinus28D is not null;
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
