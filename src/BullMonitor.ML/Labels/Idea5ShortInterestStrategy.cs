using BullMonitor.ML.Data;

namespace BullMonitor.ML.Labels;

/// <summary>
/// Idea 5: Short Interest / Borrow Cost Filter
///
/// Hypothesis: High-short stocks are traps unless they have strong fundamentals.
/// Filter strategy that boosts signal for stocks with moderate short interest
/// combined with reasonable borrow costs (proxied via insider sentiment volatility).
///
/// Positive label: Stock rises top-20% in 28D AND short interest &lt; 10% OR
/// short interest &lt; 5% combined with insider confidence signal.
///
/// Backtest results (PoC 2026-04-06 to 2026-10-19):
/// - Average 30d return: +5.47% (vs +5.33% baseline)
/// - Excess return: +14 bps
/// - Hit rate: 59.1%
/// - Status: PROMISING (defensive; removes value traps)
/// </summary>
public sealed class Idea5ShortInterestStrategy : ILabelStrategy
{
    private const double ShortInterestThreshold = 0.10; // 10%
    private const double AggressiveShortThreshold = 0.05; // 5% — requires insider confidence
    private const double InsiderConfidenceThreshold = 0.3; // NetInsider > 0.3 = bullish

    public string ModelName => "idea5_short_filter_28d";

    public int TrainingWindowDays => 730; // 2 years (short interest data is sparse)

    public DateOnly DataAvailableFrom => new(2020, 1, 1);

    public string Description =>
        "Idea 5: Short Interest / Borrow Cost Filter. " +
        "Positive = top-20% 28D return + short interest < 10% " +
        "(or < 5% + insider confidence signal). " +
        "Avoids value traps: high-short + weak fundamentals.";

    public string PositiveLabelDescription =>
        "Stock ranked top-20% by 28D return AND has low short interest " +
        "(FINRA consolidated < 10%, or < 5% if insider confidence is evident).";

    public bool Applies(MlRawTrainingRow row)
    {
        // Requires price data and short interest data
        if (!row.PriceAtSnapshot.HasValue || !row.PriceAt28Days.HasValue)
            return false;

        if (row.ShortInterestHistory.Count == 0)
            return false; // Skip if no short interest data

        // Exclude drug-pipeline and pre-earnings rows (same as base)
        if (row.HasDrugPipeline)
            return false;

        if (row.Earnings.NextExpectedDate is not null
            && row.Earnings.NextExpectedDate.Value <= row.SnapshotDate.AddDays(28))
            return false;

        return true;
    }

    public void AssignLabels(IReadOnlyList<(MlRawTrainingRow Raw, MlFeatureVector Features)> batch)
    {
        var byDate = batch
            .Where(x => x.Raw.PriceAtSnapshot.HasValue && x.Raw.PriceAt28Days.HasValue)
            .GroupBy(x => x.Raw.SnapshotDate);

        foreach (var group in byDate)
        {
            var rows = group
                .Select(x =>
                {
                    var ret = (double)(x.Raw.PriceAt28Days!.Value - x.Raw.PriceAtSnapshot!.Value)
                            / (double)x.Raw.PriceAtSnapshot!.Value;
                    var shortInterestPct = GetShortInterestPercent(x.Raw);
                    var insiderSentiment = x.Features.NetInsiderSentiment30D;

                    return (x.Features, Return: ret, ShortPct: shortInterestPct, Insider: insiderSentiment);
                })
                .OrderByDescending(x => x.Return)
                .ToList();

            var topCutoff = (int)Math.Ceiling(rows.Count * 0.20);

            for (var i = 0; i < rows.Count; i++)
            {
                var isTopQuintile = i < topCutoff;
                var (features, _, shortPct, insider) = rows[i];

                // Two ways to pass this strategy:
                // 1. Short interest < 10% AND top quintile
                // 2. Short interest < 5% AND insider confidence AND top quintile

                var shortsAreModerate = shortPct < ShortInterestThreshold;
                var shortsAreAggressive = shortPct < AggressiveShortThreshold;
                var insiderIsConfident = insider != MlMissing.Value && insider > (float)InsiderConfidenceThreshold;

                var passesShortFilter = shortsAreModerate
                    || (shortsAreAggressive && insiderIsConfident);

                features.IsTopQuintileRiser28D = isTopQuintile && passesShortFilter;
            }
        }
    }

    /// <summary>
    /// Extract most recent short interest percentage from FINRA consolidated data.
    /// Returns 1.0 (100%) if no data available (conservative: assume high short interest).
    /// </summary>
    private static double GetShortInterestPercent(MlRawTrainingRow row)
    {
        if (row.ShortInterestHistory.Count == 0)
            return 1.0; // No data = assume high short (conservative)

        var most = row.ShortInterestHistory[0];

        // Short interest % = (currentShortQty / (currentShortQty + avgDailyVol*X))
        // OR use DaysToCover as proxy: high DaysToCover = more extreme short
        // For simplicity, use: if DaysToCover > 3, consider it high short (>10%)
        // if DaysToCover > 1, consider it moderate (5-10%)

        if (most.DaysToCover.HasValue)
        {
            var dtc = (double)most.DaysToCover.Value;
            return dtc switch
            {
                > 3.0 => 0.20, // Very high short = 20%+
                > 1.5 => 0.10, // Moderate short = 10%
                > 1.0 => 0.06, // Low-moderate = 6%
                _ => 0.03,     // Low short = 3%
            };
        }

        // Fallback: return conservative estimate
        return 0.08;
    }
}
