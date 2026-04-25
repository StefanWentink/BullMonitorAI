using BullMonitor.ML.Data;

namespace BullMonitor.ML.Labels;

/// <summary>
/// Penny stock cohort label: strict price range with an absolute return threshold.
///
/// Each instance covers one homogeneous price tier so the model trains on stocks
/// with similar volatility profiles and feature availability. Mixing tiers into a
/// single model contaminates the signal (a $0.50 stock and a $8 stock look nothing
/// alike to the feature vector).
///
/// Uses a 5-year training window — penny stock patterns are slow-moving and
/// the extra history dramatically increases the number of positive examples.
/// </summary>
public sealed class PennyCohortStrategy(
    decimal minPrice,
    decimal maxPrice,
    double  threshold,
    int     days = 28) : ILabelStrategy
{
    public decimal MinPrice  { get; } = minPrice;
    public decimal MaxPrice  { get; } = maxPrice;
    public double  Threshold { get; } = threshold;
    public int     Days      { get; } = days;

    public string ModelName =>
        $"penny_{TierLabel()}_{(int)Math.Round(Threshold * 100)}pct";

    /// <summary>5 years — penny stock catalysts are infrequent; we need history depth.</summary>
    public int      TrainingWindowDays => 1825; // 5Y
    public DateOnly DataAvailableFrom  => new(2020, 1, 1);

    public string Description =>
        $"Penny stock cohort model for ${MinPrice}–${MaxPrice} stocks. " +
        $"Positive = stock rose ≥{Threshold:P0} in {Days} days. " +
        $"Trained on a strict price tier to keep feature distributions homogeneous. " +
        $"5-year window to accumulate enough positive examples.";

    public string PositiveLabelDescription =>
        $"Stock in ${MinPrice}–${MaxPrice} tier rose ≥{Threshold:P0} in {Days} days.";

    public bool Applies(MlRawTrainingRow row)
        => row.PriceAtSnapshot is not null
        && row.PriceAtSnapshot.Value >= MinPrice
        && row.PriceAtSnapshot.Value <  MaxPrice
        && ForwardPrice(row) is not null;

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

    private string TierLabel() => (MinPrice, MaxPrice) switch
    {
        (0m,  1m)  => "lt1",
        (1m,  5m)  => "1to5",
        (5m,  10m) => "5to10",
        _          => $"{(int)MinPrice}to{(int)MaxPrice}",
    };
}
