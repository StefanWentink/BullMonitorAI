using BullMonitor.ML.Data;

namespace BullMonitor.ML.Labels;

/// <summary>
/// Conviction decay predictor: positive label when the stock drops ≥ <see cref="DecayThreshold"/>%
/// within <see cref="HorizonDays"/> trading days — a proxy for thesis deterioration.
///
/// Ideally this would label on actual ConvictionScore decline, but that requires forward
/// score history in training rows (not yet available). The price-based proxy captures the
/// market's verdict: if the stock lost 10%+ in 14 days, something material changed.
///
/// When forward StockScoreHistory becomes available in training data, this strategy should
/// be upgraded to label on ConvictionScore Δ directly.
///
/// Purpose: early-warning signal for portfolio positions approaching a thesis break.
/// </summary>
public sealed class ConvictionDecayStrategy(
    double decayThreshold,
    int horizonDays,
    decimal minPrice = 0m) : ILabelStrategy
{
    public double  DecayThreshold { get; } = decayThreshold;
    public int     HorizonDays    { get; } = horizonDays;
    public decimal MinPrice       { get; } = minPrice;

    public string ModelName =>
        $"conviction_decay_{HorizonDays}d_{(int)Math.Round(DecayThreshold):D2}pt";

    public int      TrainingWindowDays => 365;
    public DateOnly DataAvailableFrom  => new(2025, 4, 1);

    public string Description =>
        $"Conviction decay: stock lost ≥{DecayThreshold:F0}% within {HorizonDays} days. " +
        $"Applies to stocks priced ≥ ${MinPrice}. " +
        "Early warning for portfolio positions — thesis may be breaking down.";

    public string PositiveLabelDescription =>
        $"Stock dropped ≥{DecayThreshold:F0}% within {HorizonDays} days (price-based thesis break proxy).";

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

            var pctDrop = (double)(fwd.Value - raw.PriceAtSnapshot.Value)
                        / (double)raw.PriceAtSnapshot.Value * 100.0;

            // Positive label = price dropped by more than the threshold percentage
            features.IsTopQuintileRiser28D = pctDrop <= -DecayThreshold;
        }
    }

    private decimal? ForwardPrice(MlRawTrainingRow row) => HorizonDays switch
    {
        7  => row.PriceAt7Days,
        14 => row.PriceAt14Days,
        _  => row.PriceAt28Days,
    };
}
