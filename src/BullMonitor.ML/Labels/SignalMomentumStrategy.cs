using BullMonitor.ML.Data;
using BullMonitor.ML.Features;

namespace BullMonitor.ML.Labels;

/// <summary>
/// The surge-detector model: uses ONLY delta-acceleration features (group J + momentum subsets).
/// Labels a row positive when the stock beat SPY by ≥<paramref name="threshold"/> over <paramref name="days"/> days.
/// The restricted feature set forces the tree to learn from CHANGES this week, not from
/// long-term fundamental positioning — which is exactly the "sudden outperformer" signal.
/// </summary>
public sealed class SignalMomentumStrategy(
    int days = 28,
    double threshold = 0.08,
    decimal minPrice = 5m) : ILabelStrategy
{
    public string ModelName => $"signal_momentum_{days}d_{(int)Math.Round(threshold * 100):D2}pct";

    public string Description =>
        $"Surge detector: uses only delta/momentum features (week-over-week changes). " +
        $"Labels: stock beat SPY by ≥{threshold:P0} within {days} days. " +
        $"Applies to stocks priced ≥ ${minPrice}. " +
        "Designed to detect when something changed this week that the market hasn't priced in yet.";

    public string PositiveLabelDescription =>
        $"Stock beat SPY by ≥{threshold:P0} within {days} days following a detectable momentum shift.";

    public int TrainingWindowDays => 1825; // 5Y — retired; fix kept for re-registration consistency
    public DateOnly DataAvailableFrom => new(2020, 1, 1);

    // Only momentum/delta features — forces the model to learn from changes, not levels.
    public string[]? FeatureColumns => Features.FeatureColumns.Momentum;

    public bool Applies(MlRawTrainingRow row)
        => row.PriceAtSnapshot is not null
        && row.PriceAtSnapshot.Value >= minPrice
        && ForwardPrice(row) is not null;

    public void AssignLabels(IReadOnlyList<(MlRawTrainingRow Raw, MlFeatureVector Features)> batch)
    {
        foreach (var (raw, features) in batch)
        {
            if (raw.SpyPriceAtSnapshot is null or <= 0m || raw.SpyPriceAt28Days is null
                || raw.PriceAtSnapshot is null or <= 0m || ForwardPrice(raw) is null)
            {
                features.IsTopQuintileRiser28D = false;
                continue;
            }

            var stockReturn = (double)(ForwardPrice(raw)!.Value - raw.PriceAtSnapshot.Value)
                            / (double)raw.PriceAtSnapshot.Value;
            var spyReturn   = (double)(raw.SpyPriceAt28Days.Value - raw.SpyPriceAtSnapshot.Value)
                            / (double)raw.SpyPriceAtSnapshot.Value;
            features.IsTopQuintileRiser28D = (stockReturn - spyReturn) >= threshold;
        }
    }

    private decimal? ForwardPrice(MlRawTrainingRow raw) => days switch
    {
        <= 14 => raw.PriceAt14Days,
        _     => raw.PriceAt28Days,
    };
}
