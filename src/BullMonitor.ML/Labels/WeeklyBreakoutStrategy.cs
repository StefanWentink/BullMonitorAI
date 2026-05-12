using BullMonitor.ML.Data;

namespace BullMonitor.ML.Labels;

/// <summary>
/// Parameterised breakout detector for ML-02a and ML-02b variants.
/// Positive label = stock rose ≥ <see cref="ThresholdPct"/> within <see cref="WindowDays"/> trading days,
/// preceded by a calm period (prior <see cref="CalmDays"/> trading days had &lt; <see cref="CalmMaxPct"/> cumulative gain).
///
/// Window → forward price mapping:
///   3–5 trading days → PriceAt7Days (7 calendar days)
///   10–15 trading days → PriceAt14Days (14 calendar days)
///   20+ trading days → PriceAt28Days (28 calendar days)
///
/// The 3-day variants use PriceAt7Days (slightly wider than ideal); true intra-week
/// granularity requires daily forward prices to be added later.
/// </summary>
public sealed class WeeklyBreakoutStrategy(
    int windowDays,
    double thresholdPct,
    int calmDays = 5,
    double calmMaxPct = 0.10) : ILabelStrategy
{
    public int WindowDays { get; } = windowDays;
    public double ThresholdPct { get; } = thresholdPct;
    public int CalmDays { get; } = calmDays;
    public double CalmMaxPct { get; } = calmMaxPct;

    private const decimal MinPrice = 10m;

    public string ModelName =>
        $"breakout_{WindowDays}d_{(int)Math.Round(ThresholdPct * 100)}pct" +
        (CalmMaxPct != 0.10 ? $"_calm{(int)Math.Round(CalmMaxPct * 100)}" : "") +
        (CalmDays != 5 ? $"_cw{CalmDays}" : "");

    public int TrainingWindowDays => 730; // 2 years — breakouts are relatively frequent events
    public DateOnly DataAvailableFrom => new(2025, 4, 1); // price data available from this date

    public string Description =>
        $"Breakout detector: stock rose ≥{ThresholdPct:P0} within {WindowDays} trading days. " +
        $"Calm gate: prior {CalmDays}d < {CalmMaxPct:P0} gain. Min price ${MinPrice}.";

    public string PositiveLabelDescription =>
        $"Stock rose ≥{ThresholdPct:P0} within {WindowDays} trading days from snapshot, " +
        $"preceded by a calm period (<{CalmMaxPct:P0} gain in prior {CalmDays} trading days).";

    public bool Applies(MlRawTrainingRow row)
        => row.PriceAtSnapshot is not null and > 0m
        && row.PriceAtSnapshot.Value >= MinPrice
        && ForwardPrice(row) is not null
        && HasCalmPeriod(row);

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

            var returnPct = (double)(fwd.Value - raw.PriceAtSnapshot.Value)
                          / (double)raw.PriceAtSnapshot.Value;

            features.IsTopQuintileRiser28D = returnPct >= ThresholdPct;
        }
    }

    private decimal? ForwardPrice(MlRawTrainingRow row) => WindowDays switch
    {
        <= 5 => row.PriceAt7Days,
        <= 15 => row.PriceAt14Days,
        _ => row.PriceAt28Days,
    };

    /// <summary>
    /// Checks that the stock was "calm" before the snapshot: the cumulative return
    /// over the last <see cref="CalmDays"/> trading days in <see cref="MlRawTrainingRow.Prices30D"/>
    /// was below <see cref="CalmMaxPct"/>.
    /// </summary>
    private bool HasCalmPeriod(MlRawTrainingRow row)
    {
        if (row.Prices30D.Count < 2)
            return false; // insufficient backward data — exclude from training

        // Prices30D is ordered most-recent-first (same as other history lists).
        // Take the last CalmDays prices before snapshot to check calm.
        var relevantPrices = row.Prices30D
            .OrderByDescending(p => p.Date)
            .Take(CalmDays + 1) // +1 to compute return from start to end of window
            .ToList();

        if (relevantPrices.Count < 2)
            return false;

        var newest = relevantPrices[0].Close;
        var oldest = relevantPrices[^1].Close;

        if (oldest <= 0m)
            return false;

        var calmReturn = (double)(newest - oldest) / (double)oldest;
        return calmReturn < CalmMaxPct;
    }
}
