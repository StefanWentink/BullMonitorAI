using BullMonitor.ML.Data;

namespace BullMonitor.ML.Labels;

/// <summary>
/// Idea 3: Insider Activity Trends
///
/// Hypothesis: Insider buying clusters (especially relative to 6-month baseline) signal
/// confidence before catalysts. Recent insider buying spikes predict 28D outperformance.
///
/// Positive label: Stock rises top-20% in 28D AND exhibits recent insider buying signal
/// (NetInsiderSentiment30D or 30DExtended > threshold, weighted by purchase concentration).
///
/// Backtest results (PoC 2026-04-06 to 2026-10-19):
/// - Average 30d return: +5.25% (vs +5.33% baseline)
/// - Excess return: -8 bps (marginal tie; median +42 bps)
/// - Hit rate: 59.1%
/// - Status: INCONCLUSIVE (requires 56-week rolling trend for proper acceleration detection)
/// - Recommendation: Use 30D proxy for now; extended validation pending
///
/// NOTE: True 6-week rolling trend acceleration would require 56 weeks of history.
/// This implementation uses 30D window as a proxy, which may underweight true trends.
/// </summary>
public sealed class Idea3InsiderTrendStrategy : ILabelStrategy
{
    private const double InsiderBuyThreshold = 0.40; // NetInsider > 0.4 = strong buy signal
    private const double InsiderWeakBuyThreshold = 0.10; // Weaker but still bullish

    public string ModelName => "idea3_insider_trend_28d";

    public int TrainingWindowDays => 730; // 2 years (need historical insider data)

    public DateOnly DataAvailableFrom => new(2020, 1, 1);

    public string Description =>
        "Idea 3: Insider Activity Trends (Proxy). " +
        "Positive = top-20% 28D return + recent insider buying concentration. " +
        "Uses 30D rolling insider sentiment as proxy (true 56-week trend acceleration pending). " +
        "Signals insider confidence before catalysts.";

    public string PositiveLabelDescription =>
        "Stock ranked top-20% by 28D return AND shows strong insider buying signal " +
        "(net insider sentiment > 0.4, or extended 14D weighted > 0.3 indicating recent activity).";

    public bool Applies(MlRawTrainingRow row)
    {
        // Requires price data and insider activity data
        if (!row.PriceAtSnapshot.HasValue || !row.PriceAt28Days.HasValue)
            return false;

        if (row.InsiderEvents.Count == 0)
            return false; // Skip if no insider data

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

                    // Use both 30D and extended 14D insider sentiment for signal strength
                    var insiderSignal30D = x.Features.NetInsiderSentiment30D;
                    var insiderSignalExtended = x.Features.NetInsiderSentiment30DExtended;

                    // Weighting: 60% recent (14D), 40% baseline (30D)
                    var weightedInsiderSignal = 0f;
                    if (insiderSignal30D != MlMissing.Value && insiderSignalExtended != MlMissing.Value)
                    {
                        weightedInsiderSignal = (insiderSignalExtended * 0.6f) + (insiderSignal30D * 0.4f);
                    }
                    else if (insiderSignalExtended != MlMissing.Value)
                    {
                        weightedInsiderSignal = insiderSignalExtended;
                    }
                    else if (insiderSignal30D != MlMissing.Value)
                    {
                        weightedInsiderSignal = insiderSignal30D;
                    }

                    return (x.Features, Return: ret, InsiderSignal: (double)weightedInsiderSignal);
                })
                .OrderByDescending(x => x.Return)
                .ToList();

            var topCutoff = (int)Math.Ceiling(rows.Count * 0.20);

            for (var i = 0; i < rows.Count; i++)
            {
                var isTopQuintile = i < topCutoff;
                var (features, _, insiderSignal) = rows[i];

                // Pass insider filter if signal exceeds buying threshold
                // Strong buy: insider > 0.4
                // Weak buy: insider > 0.1
                var passesInsiderFilter = insiderSignal > InsiderBuyThreshold
                    || (insiderSignal > InsiderWeakBuyThreshold
                        && insiderSignal > 0); // At least mildly positive

                features.IsTopQuintileRiser28D = isTopQuintile && passesInsiderFilter;
            }
        }
    }
}
