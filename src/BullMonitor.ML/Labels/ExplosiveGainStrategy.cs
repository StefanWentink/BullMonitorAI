using BullMonitor.ML.Data;

namespace BullMonitor.ML.Labels;

/// <summary>
/// Absolute tier-based return label for small-cap and penny stocks.
///
/// The threshold is intentionally HIGHER for cheaper stocks because they carry
/// much larger daily volatility — a 30% move on a $1 stock is routine noise,
/// whereas on an $8 stock it signals genuine momentum. The tiers are calibrated
/// against typical daily-volatility ranges per price bucket:
///
///   &lt; $1   → 500%  (daily vol ~15-25%, so 30% can happen in 2 days)
///   &lt; $5   → 150%  (daily vol ~5-15%)
///   &lt; $10  →  75%  (daily vol ~3-8%)
///   &lt; $20  →  40%  (daily vol ~2-5%)
///   &lt; $50  →  20%  (daily vol ~1-3%)
///
/// Capped at $50: stocks above $50 are mid-large caps where "explosive"
/// percentage moves are rare and the <see cref="AbsoluteReturnStrategy"/>
/// outperformer models are more appropriate.
/// </summary>
public sealed class ExplosiveGainStrategy : ILabelStrategy
{
    /// <summary>Stocks at or above this price at snapshot are excluded entirely.</summary>
    public decimal MaxPriceFilter { get; init; } = 50m;

    public string ModelName => "explosive_gains";

    /// <inheritdoc/>
    public int      TrainingWindowDays => 1825; // 5Y
    public DateOnly DataAvailableFrom  => new(2020, 1, 1);

    public string Description =>
        "Explosive gain predictor for penny and small-cap stocks (priced below $50). " +
        "Thresholds scale UP for cheaper stocks to filter out normal volatility noise: " +
        "<$1→500%, <$5→150%, <$10→75%, <$20→40%, <$50→20%. " +
        "Positive label = stock hit its tier threshold within 28 days.";

    public string PositiveLabelDescription =>
        "Stock hit tier threshold in 28 days: <$1→500%, <$5→150%, <$10→75%, <$20→40%, <$50→20%.";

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

    /// <summary>
    /// Thresholds scale inversely with price — cheaper stocks need larger % moves
    /// to stand out above their normal daily volatility noise floor.
    /// </summary>
    private static bool IsExplosive(decimal price, double returnPct) => price switch
    {
        < 1m  => returnPct >= 5.00,   // 500% — daily vol ~20%; 30% can happen in 2 days
        < 5m  => returnPct >= 1.50,   // 150% — daily vol ~10%
        < 10m => returnPct >= 0.75,   //  75% — daily vol ~5%
        < 20m => returnPct >= 0.40,   //  40% — daily vol ~3%
        _     => returnPct >= 0.20,   //  20% — daily vol ~2%
    };

    /// <summary>Returns the threshold for a given price — used by the admin UI.</summary>
    public static double ThresholdFor(decimal price) => price switch
    {
        < 1m  => 5.00,
        < 5m  => 1.50,
        < 10m => 0.75,
        < 20m => 0.40,
        _     => 0.20,
    };
}
