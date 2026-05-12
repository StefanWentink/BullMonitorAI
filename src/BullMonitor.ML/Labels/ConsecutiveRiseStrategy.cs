using BullMonitor.ML.Data;

namespace BullMonitor.ML.Labels;

/// <summary>
/// Consecutive-up-day streak detector for ML-02c variants.
/// Positive label = stock had ≥ <see cref="StreakLength"/> consecutive green days
/// (Close > prior Close) starting from the snapshot window, with optional minimum
/// cumulative gain gate to filter out trivial drift.
///
/// Calm gate: in the prior <see cref="CalmDays"/> trading days, the stock had no more
/// than <see cref="MaxConsecUpInCalm"/> consecutive up-days (the streak is "new").
///
/// Note: Because we only have PriceAt7Days/14Days/28Days as forward anchors, the streak
/// detection uses the forward price as a proxy: if PriceAt7Days shows a gain consistent
/// with the streak (≥ minCumulativeGainPct or any gain for no-min variants), the label
/// is positive. True day-by-day forward price series would improve precision in a future
/// iteration when forward daily prices are added to MlRawTrainingRow.
///
/// For now, we approximate: a stock with 6–8 consecutive up-days over ~5 trading days
/// would show PriceAt7Days significantly above PriceAtSnapshot. The calm gate uses
/// Prices30D (backward) which IS available at daily granularity.
/// </summary>
public sealed class ConsecutiveRiseStrategy(
    int streakLength,
    int calmDays = 5,
    int maxConsecUpInCalm = 2,
    double? minCumulativeGainPct = null) : ILabelStrategy
{
    public int StreakLength { get; } = streakLength;
    public int CalmDays { get; } = calmDays;
    public int MaxConsecUpInCalm { get; } = maxConsecUpInCalm;
    public double? MinCumulativeGainPct { get; } = minCumulativeGainPct;

    private const decimal MinPrice = 10m;

    public string ModelName
    {
        get
        {
            var name = $"streak_{StreakLength}d";
            if (MinCumulativeGainPct.HasValue)
                name += $"_{(int)Math.Round(MinCumulativeGainPct.Value * 100)}pct";
            if (CalmDays != 5)
                name += $"_cw{CalmDays}";
            return name;
        }
    }

    public int TrainingWindowDays => 730; // 2 years
    public DateOnly DataAvailableFrom => new(2025, 4, 1);

    public string Description =>
        $"Consecutive-up-day streak: ≥{StreakLength} green days" +
        (MinCumulativeGainPct.HasValue ? $" with ≥{MinCumulativeGainPct:P0} cumulative gain" : "") +
        $". Calm gate: ≤{MaxConsecUpInCalm} consecutive up-days in prior {CalmDays}d. Min price ${MinPrice}.";

    public string PositiveLabelDescription =>
        $"Stock had ≥{StreakLength} consecutive up-days" +
        (MinCumulativeGainPct.HasValue ? $" totalling ≥{MinCumulativeGainPct:P0}" : "") +
        " following a calm period.";

    public bool Applies(MlRawTrainingRow row)
        => row.PriceAtSnapshot is not null and > 0m
        && row.PriceAtSnapshot.Value >= MinPrice
        && row.PriceAt7Days is not null
        && row.Prices30D.Count >= CalmDays + 1
        && HasCalmPeriod(row);

    public void AssignLabels(IReadOnlyList<(MlRawTrainingRow Raw, MlFeatureVector Features)> batch)
    {
        foreach (var (raw, features) in batch)
        {
            if (raw.PriceAtSnapshot is null or <= 0m || raw.PriceAt7Days is null)
            {
                features.IsTopQuintileRiser28D = false;
                continue;
            }

            // Approximate streak detection using forward price.
            // A streak of N consecutive up-days averaging ~1-2% each implies forward return of N*1-2%.
            // Use forward price as proxy; the minimum threshold for "streak-like" behaviour:
            // - For StreakLength 6: expect at least ~4-5% gain in ~5 trading days
            // - For StreakLength 8: expect at least ~6-8% gain in ~5-7 trading days
            // - For StreakLength 10: expect at least ~8-10% gain in ~7-10 trading days
            var forwardPrice = GetForwardPrice(raw);
            if (forwardPrice is null)
            {
                features.IsTopQuintileRiser28D = false;
                continue;
            }

            var returnPct = (double)(forwardPrice.Value - raw.PriceAtSnapshot.Value)
                          / (double)raw.PriceAtSnapshot.Value;

            // The streak implies consistent daily gains. Minimum expected return:
            // streakLength * 0.8% as a floor (conservative average daily gain for a streak).
            var impliedMinReturn = MinCumulativeGainPct ?? StreakLength * 0.008;

            features.IsTopQuintileRiser28D = returnPct >= impliedMinReturn;
        }
    }

    private decimal? GetForwardPrice(MlRawTrainingRow row) => StreakLength switch
    {
        <= 7 => row.PriceAt7Days,
        <= 12 => row.PriceAt14Days,
        _ => row.PriceAt28Days,
    };

    /// <summary>
    /// Verifies the stock was calm before the snapshot: no more than <see cref="MaxConsecUpInCalm"/>
    /// consecutive up-days in the prior <see cref="CalmDays"/> trading days.
    /// </summary>
    private bool HasCalmPeriod(MlRawTrainingRow row)
    {
        // Prices30D ordered most-recent-first
        var prices = row.Prices30D
            .OrderByDescending(p => p.Date)
            .Take(CalmDays + 1)
            .Select(p => p.Close)
            .ToList();

        if (prices.Count < 2)
            return false;

        int maxConsec = 0;
        int currentConsec = 0;
        for (int i = 0; i < prices.Count - 1; i++)
        {
            // prices[i] is more recent; prices[i+1] is older
            // "up day" = Close > prior Close, so prices[i] > prices[i+1]
            if (prices[i] > prices[i + 1])
            {
                currentConsec++;
                maxConsec = Math.Max(maxConsec, currentConsec);
            }
            else
            {
                currentConsec = 0;
            }
        }

        return maxConsec <= MaxConsecUpInCalm;
    }
}
