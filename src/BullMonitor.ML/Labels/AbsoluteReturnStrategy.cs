using BullMonitor.ML.Data;

namespace BullMonitor.ML.Labels;

/// <summary>
/// Absolute return threshold label with optional price floor and ceiling.
///
/// Positive = stock achieved ≥ <paramref name="threshold"/> return within
/// <paramref name="days"/> trading days from snapshot.
///
/// <paramref name="minPrice"/> excludes penny stocks whose high daily volatility
/// makes short-term absolute % moves unreliable signals.
/// <paramref name="maxPrice"/> is null for the outperformer models (no ceiling).
/// </summary>
public sealed class AbsoluteReturnStrategy(
    int days,
    double threshold,
    decimal minPrice  = 0m,
    decimal? maxPrice = null) : ILabelStrategy
{
    public int     Days      { get; } = days;
    public double  Threshold { get; } = threshold;
    public decimal MinPrice  { get; } = minPrice;
    public decimal? MaxPrice { get; } = maxPrice;

    public string ModelName =>
        $"outperformer_{Days}d_{(int)Math.Round(Threshold * 100):D2}pct";

    public int      TrainingWindowDays => 1825; // 5Y — more history = better generalisation for outperformer tiers
    public DateOnly DataAvailableFrom  => new(2020, 1, 1);

    public string Description =>
        $"Absolute outperformer: stock rose ≥{Threshold:P0} within {Days} trading days. " +
        (MinPrice > 0 ? $"Applies only to stocks priced ≥ ${MinPrice}. " : "") +
        (MaxPrice.HasValue ? $"Capped at ${MaxPrice} (penny stocks have separate models). " : "") +
        "Cross-market agnostic — a strong signal regardless of what peers did on the same date.";

    public string PositiveLabelDescription =>
        $"Stock returned ≥{Threshold:P0} in {Days} days from the snapshot date.";

    public bool Applies(MlRawTrainingRow row)
        => ForwardPrice(row) is not null
        && row.PriceAtSnapshot is not null
        && row.PriceAtSnapshot.Value >= MinPrice
        && (MaxPrice is null || row.PriceAtSnapshot.Value < MaxPrice.Value)
        && row.PriceAtSnapshot.Value > 0m;

    public void AssignLabels(IReadOnlyList<(MlRawTrainingRow Raw, MlFeatureVector Features)> batch)
    {
        foreach (var (raw, features) in batch)
        {
            var fwd = ForwardPrice(raw);
            if (fwd is null || raw.PriceAtSnapshot is null or <= 0m)
            {
                features.IsTopQuintileRiser28D = false;
                continue;
            }

            var ret = (double)(fwd.Value - raw.PriceAtSnapshot.Value)
                    / (double)raw.PriceAtSnapshot.Value;

            features.IsTopQuintileRiser28D = ret >= Threshold;
        }
    }

    private decimal? ForwardPrice(MlRawTrainingRow row) => Days switch
    {
        7  => row.PriceAt7Days,
        14 => row.PriceAt14Days,
        _  => row.PriceAt28Days,
    };
}
