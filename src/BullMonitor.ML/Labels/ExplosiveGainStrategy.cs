using BullMonitor.ML.Data;

namespace BullMonitor.ML.Labels;

/// <summary>
/// Absolute tier-based return label for small-cap and penny stocks.
/// Thresholds are configurable so multiple variants can be trained and compared by AUC.
///
/// The threshold is intentionally HIGHER for cheaper stocks because they carry
/// much larger daily volatility — a 30% move on a $1 stock is routine noise,
/// whereas on an $8 stock it signals genuine momentum.
///
/// Capped at $50: stocks above $50 are mid-large caps where "explosive"
/// percentage moves are rare and the <see cref="AbsoluteReturnStrategy"/>
/// outperformer models are more appropriate.
/// </summary>
public sealed class ExplosiveGainStrategy : ILabelStrategy
{
    /// <summary>Stocks at or above this price at snapshot are excluded entirely.</summary>
    public decimal MaxPriceFilter { get; init; } = 50m;

    // Tier thresholds — fraction (e.g. 5.00 = 500%). Property names map to price < $1/$5/$10/$20/$50.
    public double Tier1Threshold  { get; init; } = 5.00;   // < $1   default 500%
    public double Tier5Threshold  { get; init; } = 1.50;   // < $5   default 150%
    public double Tier10Threshold { get; init; } = 0.75;   // < $10  default  75%
    public double Tier20Threshold { get; init; } = 0.40;   // < $20  default  40%
    public double Tier50Threshold { get; init; } = 0.20;   // < $50  default  20%

    /// <summary>
    /// Model name encodes all five tier thresholds so every variant produces a unique file.
    /// Format: explosive_gains_t1{x}_t5{x}_t10{x}_t20{x}_t50{x}  (values in whole percent)
    /// </summary>
    public string ModelName =>
        $"explosive_gains" +
        $"_t1{(int)(Tier1Threshold  * 100)}" +
        $"_t5{(int)(Tier5Threshold  * 100)}" +
        $"_t10{(int)(Tier10Threshold * 100)}" +
        $"_t20{(int)(Tier20Threshold * 100)}" +
        $"_t50{(int)(Tier50Threshold * 100)}";

    public int      TrainingWindowDays => 1825; // 5Y
    public DateOnly DataAvailableFrom  => new(2020, 1, 1);

    public string Description =>
        $"Explosive gain predictor for penny/small-cap stocks (below ${MaxPriceFilter}). " +
        $"Tiers: <$1→{Tier1Threshold * 100:F0}%, <$5→{Tier5Threshold * 100:F0}%, " +
        $"<$10→{Tier10Threshold * 100:F0}%, <$20→{Tier20Threshold * 100:F0}%, <$50→{Tier50Threshold * 100:F0}%. " +
        "Positive label = stock hit tier threshold within 28 days.";

    public string PositiveLabelDescription =>
        $"Hit tier threshold in 28d: " +
        $"<$1→{Tier1Threshold * 100:F0}%, <$5→{Tier5Threshold * 100:F0}%, " +
        $"<$10→{Tier10Threshold * 100:F0}%, <$20→{Tier20Threshold * 100:F0}%, <$50→{Tier50Threshold * 100:F0}%.";

    public bool Applies(MlRawTrainingRow row)
        => row.PriceAtSnapshot.HasValue
        && row.PriceAtSnapshot.Value < MaxPriceFilter
        && row.PriceAtSnapshot.Value > 0m;

    public void AssignLabels(IReadOnlyList<(MlRawTrainingRow Raw, MlFeatureVector Features)> batch)
    {
        foreach (var (raw, features) in batch)
        {
            if (!raw.PriceAtSnapshot.HasValue || !raw.PriceAt28Days.HasValue
                || raw.PriceAtSnapshot.Value <= 0m)
            {
                features.IsTopQuintileRiser28D = false;
                continue;
            }

            var returnPct = (double)(raw.PriceAt28Days.Value - raw.PriceAtSnapshot.Value)
                          / (double)raw.PriceAtSnapshot.Value;

            features.IsTopQuintileRiser28D = IsExplosive(raw.PriceAtSnapshot.Value, returnPct);
        }
    }

    private bool IsExplosive(decimal price, double returnPct) => price switch
    {
        < 1m  => returnPct >= Tier1Threshold,
        < 5m  => returnPct >= Tier5Threshold,
        < 10m => returnPct >= Tier10Threshold,
        < 20m => returnPct >= Tier20Threshold,
        _     => returnPct >= Tier50Threshold,
    };

    /// <summary>Returns the applicable threshold for a given price — used by the admin UI.</summary>
    public double ThresholdFor(decimal price) => price switch
    {
        < 1m  => Tier1Threshold,
        < 5m  => Tier5Threshold,
        < 10m => Tier10Threshold,
        < 20m => Tier20Threshold,
        _     => Tier50Threshold,
    };
}
