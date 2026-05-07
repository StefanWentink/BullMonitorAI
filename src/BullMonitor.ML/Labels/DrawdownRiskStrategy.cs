using BullMonitor.ML.Data;

namespace BullMonitor.ML.Labels;

/// <summary>
/// Drawdown risk label: positive when the stock drops ≥ <see cref="MaxDrawdownThreshold"/>
/// within <see cref="HorizonDays"/> trading days from the snapshot date.
///
/// Uses the forward price at the horizon as a proxy — the true intraday min-price
/// would require an additional data column (MinPriceAt28Days). This approximation
/// undercounts: if price recovers by day 28, a mid-window drawdown is missed.
/// Still, a ≥15% endpoint drop guarantees a ≥15% max drawdown occurred.
///
/// Purpose: penalise ConvictionScore when P(drawdown) exceeds a configurable threshold.
/// </summary>
public sealed class DrawdownRiskStrategy(
    double maxDrawdownThreshold,
    int horizonDays,
    decimal minPrice = 0m) : ILabelStrategy
{
    public double  MaxDrawdownThreshold { get; } = maxDrawdownThreshold;
    public int     HorizonDays          { get; } = horizonDays;
    public decimal MinPrice             { get; } = minPrice;

    public string ModelName =>
        $"drawdown_risk_{HorizonDays}d_{(int)Math.Round(MaxDrawdownThreshold * 100):D2}pct";

    public int      TrainingWindowDays => 1825;
    public DateOnly DataAvailableFrom  => new(2020, 1, 1);

    public string Description =>
        $"Drawdown risk: stock dropped ≥{MaxDrawdownThreshold:P0} within {HorizonDays} days. " +
        $"Applies to stocks priced ≥ ${MinPrice}. " +
        "Used as a risk overlay — high probability reduces ConvictionScore.";

    public string PositiveLabelDescription =>
        $"Stock lost ≥{MaxDrawdownThreshold:P0} within {HorizonDays} days from the snapshot date.";

    public bool Applies(MlRawTrainingRow row)
        => ForwardPrice(row) is not null
        && row.PriceAtSnapshot is not null
        && row.PriceAtSnapshot.Value >= MinPrice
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

            // Positive label = drawdown occurred (negative return exceeding threshold)
            features.IsTopQuintileRiser28D = ret <= -MaxDrawdownThreshold;
        }
    }

    private decimal? ForwardPrice(MlRawTrainingRow row) => HorizonDays switch
    {
        7  => row.PriceAt7Days,
        14 => row.PriceAt14Days,
        _  => row.PriceAt28Days,
    };
}
