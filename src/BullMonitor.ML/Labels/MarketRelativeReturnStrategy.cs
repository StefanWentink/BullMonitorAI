using BullMonitor.ML.Data;
using BullMonitor.ML.Features;

namespace BullMonitor.ML.Labels;

/// <summary>
/// Labels a row positive when the stock beat SPY by at least <paramref name="threshold"/> over 28 days.
/// Requires SPY price data to be present in <see cref="MlRawTrainingRow.SpyPriceAtSnapshot"/> and
/// <see cref="MlRawTrainingRow.SpyPriceAt28Days"/>. Rows without SPY data are labelled false.
/// Uses all features including the market-relative return columns.
/// </summary>
public sealed class MarketRelativeReturnStrategy(
    double threshold = 0.05,
    decimal minPrice = 10m) : ILabelStrategy
{
    public string ModelName => $"market_relative_28d_{(int)Math.Round(threshold * 100):D2}pct";

    public string Description =>
        $"Market-relative outperformer: stock beat SPY by ≥{threshold:P0} over 28 days. " +
        $"Applies to stocks priced ≥ ${minPrice}. " +
        "Positive label = genuine alpha, not just a rising tide.";

    public string PositiveLabelDescription =>
        $"Stock returned ≥{threshold:P0} more than SPY over 28 days from the snapshot date.";

    public int TrainingWindowDays => 1825; // 5Y — SPY prices available from 2020; more bull/bear regime coverage
    public DateOnly DataAvailableFrom => new(2020, 1, 1);

    public bool Applies(MlRawTrainingRow row)
        => row.PriceAtSnapshot is not null
        && row.PriceAtSnapshot.Value >= minPrice
        && row.PriceAt28Days is not null;

    public void AssignLabels(IReadOnlyList<(MlRawTrainingRow Raw, MlFeatureVector Features)> batch)
    {
        foreach (var (raw, features) in batch)
        {
            if (raw.SpyPriceAtSnapshot is null or <= 0m || raw.SpyPriceAt28Days is null
                || raw.PriceAtSnapshot is null or <= 0m || raw.PriceAt28Days is null)
            {
                features.IsTopQuintileRiser28D = false;
                continue;
            }

            var stockReturn = (double)(raw.PriceAt28Days.Value - raw.PriceAtSnapshot.Value)
                            / (double)raw.PriceAtSnapshot.Value;
            var spyReturn   = (double)(raw.SpyPriceAt28Days.Value - raw.SpyPriceAtSnapshot.Value)
                            / (double)raw.SpyPriceAtSnapshot.Value;
            features.IsTopQuintileRiser28D = (stockReturn - spyReturn) >= threshold;
        }
    }
}
