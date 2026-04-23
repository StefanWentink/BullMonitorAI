using BullMonitor.ML.Data;

namespace BullMonitor.ML.Features;

/// <summary>
/// Converts a <see cref="MlRawTrainingRow"/> into a flat <see cref="MlFeatureVector"/>
/// by aggregating event windows, computing deltas, and normalising values.
/// Pure static — no I/O, no DI.
/// </summary>
public static class FeatureBuilder
{
    public static MlFeatureVector Build(MlRawTrainingRow row, bool computeLabel = true)
        => new()
        {
            // ── B: analyst events ─────────────────────────────────────────────
            RankWtdBuyScore7D = RankWeightedScore(row.AnalystEvents, row.SnapshotDate, 7, isBuy: true),
            RankWtdSellScore7D = RankWeightedScore(row.AnalystEvents, row.SnapshotDate, 7, isBuy: false),
            RankWtdBuyScore14D = RankWeightedScore(row.AnalystEvents, row.SnapshotDate, 14, isBuy: true),
            RankWtdSellScore14D = RankWeightedScore(row.AnalystEvents, row.SnapshotDate, 14, isBuy: false),
            InitiationCount14D = CountByAction(row.AnalystEvents, row.SnapshotDate, 14, "initiated"),
            TopInitiationCount14D = CountTopInitiations(row.AnalystEvents, row.SnapshotDate, 14),
            ReiterationBuyCount14D = CountReiterationBuys(row.AnalystEvents, row.SnapshotDate, 14),
            DowngradeCount14D = CountByAction(row.AnalystEvents, row.SnapshotDate, 14, "downgraded"),
            WtdPtRevisionPct14D = WeightedPtRevision(row.AnalystEvents, row.SnapshotDate, 14),
            NetUpgradeSentiment14D = NetUpgradeSentiment(row.AnalystEvents, row.SnapshotDate, 14),
            HighConvictionScore14D = HighConvictionScore(row.AnalystEvents, row.SnapshotDate, 14),
            PtRevisionUpCount30D = PtRevisionUpCount(row.AnalystEvents, row.SnapshotDate, 30),

            // ── C: consensus deltas ───────────────────────────────────────────
            AllBuyPctDelta14D = ConsensusBuyPctDelta(row.ConsensusNow, row.ConsensusMinus14D),
            TopBuyPctDelta14D = ConsensusBuyPctDelta(row.ConsensusTopNow, row.ConsensusMinus14D),
            SmartMoneyDivergence = SmartMoneyDiv(row.ConsensusNow, row.ConsensusTopNow),

            // ── D: insider events ─────────────────────────────────────────────
            InformativeBuys30D = InformativeCount(row.InsiderEvents, row.SnapshotDate, 30, "Buy"),
            InformativeSells30D = InformativeCount(row.InsiderEvents, row.SnapshotDate, 30, "Sell"),
            NetInsiderSentiment30D = NetInsider(row.InsiderEvents, row.SnapshotDate, 30),
            InsiderClusterBuy14D = ClusterBuy(row.InsiderEvents, row.SnapshotDate, 14),
            InformativeBuys90D = InformativeCount(row.InsiderEvents, row.SnapshotDate, 90, "Buy"),
            NetInsiderSentiment90D = NetInsider(row.InsiderEvents, row.SnapshotDate, 90),

            // ── E: options ────────────────────────────────────────────────────
            PutCallRatio = MlMissing.From(row.Options?.PutCallRatio),
            PutCallRatioDelta5D = OptionsDelta(row.Options, row.OptionsMinus5D),
            ImpliedVolatility = MlMissing.From(row.Options?.ImpliedVolatility),
            IvDelta5D = IvDelta(row.Options, row.OptionsMinus5D),
            CallVolumeSpike = CallSpike(row.Options, row.OptionsLast20D),

            // ── F: hedge funds ────────────────────────────────────────────────
            HedgeFundHolderChangePct = HfHolderPct(row.HedgeFund, row.HedgeFundPrior),
            HedgeFundSharesChangePct = HfSharesPct(row.HedgeFund, row.HedgeFundPrior),
            IsHedgeFundAccumulating = HfAccumulating(row.HedgeFund),

            // ── G: earnings ───────────────────────────────────────────────────
            LastEpsSurprisePct = MlMissing.From(row.Earnings.LastEpsSurprisePct),
            LastRevSurprisePct = MlMissing.From(row.Earnings.LastRevSurprisePct),
            EpsBeatStreak = row.Earnings.EpsBeatStreak,
            RevBeatStreak = row.Earnings.RevBeatStreak,
            DaysUntilEarnings = DaysUntil(row.Earnings.NextExpectedDate, row.SnapshotDate),
            DaysSinceEarnings = DaysSince(row.Earnings.LastReportedDate, row.SnapshotDate),

            // ── H: dividend ───────────────────────────────────────────────────
            DividendYield = MlMissing.From(row.Dividend?.Yield),
            DaysToExDate = DaysUntil(row.Dividend?.NextExDate, row.SnapshotDate),

            // ── I: price momentum ─────────────────────────────────────────────
            Return5D = PriceReturn(row.Prices30D, row.SnapshotDate, 5),
            Return10D = PriceReturn(row.Prices30D, row.SnapshotDate, 10),
            Return20D = PriceReturn(row.Prices30D, row.SnapshotDate, 20),
            VolumeSpike = ComputeVolumeSpike(row.Prices30D, row.SnapshotDate),
            PriceVsSma20 = ComputePriceVsSma20(row.Prices30D, row.SnapshotDate),
            RsRating = MlMissing.From(row.RsRating),

            // Label assigned later by LabelAssigner
            IsTopQuintileRiser28D = false,
        };

    // ── B helpers — rank-weighted analyst event scoring ───────────────────────

    /// <summary>
    /// Each analyst event contributes: successRate × recencyDecay × directionSign.
    /// recencyDecay = exp(-daysSinceEvent / halfLife) where halfLife = 7 days.
    /// This means an event from today has weight 1.0, one from 7 days ago 0.37, 14 days ago 0.14.
    /// successRate defaults to 0.5 when unknown.
    /// </summary>
    private static float RankWeightedScore(
        IReadOnlyList<AnalystEvent> events, DateOnly date, int windowDays, bool isBuy)
    {
        var cutoff = date.AddDays(-windowDays);
        var relevant = events.Where(e =>
            e.RatingDate > cutoff && e.RatingDate <= date
            && IsBuyDirection(e) == isBuy).ToList();

        if (relevant.Count == 0) return MlMissing.Value;

        return (float)relevant.Sum(e =>
        {
            var daysSince = (date.DayNumber - e.RatingDate.DayNumber);
            var recencyDecay = Math.Exp(-daysSince / 7.0);
            var successRate = e.AnalystSuccessRate ?? 0.5;
            return successRate * recencyDecay;
        });
    }

    private static bool IsBuyDirection(AnalystEvent e)
        => e.NewRating.Equals("buy", StringComparison.OrdinalIgnoreCase)
        || e.Action?.Equals("upgraded", StringComparison.OrdinalIgnoreCase) == true;

    private static float CountByAction(
        IReadOnlyList<AnalystEvent> events, DateOnly date, int days, string action)
    {
        var cutoff = date.AddDays(-days);
        return events.Count(e =>
            e.RatingDate > cutoff && e.RatingDate <= date
            && e.Action?.Equals(action, StringComparison.OrdinalIgnoreCase) == true);
    }

    private static float CountTopInitiations(
        IReadOnlyList<AnalystEvent> events, DateOnly date, int days)
    {
        var cutoff = date.AddDays(-days);
        return events.Count(e =>
            e.RatingDate > cutoff && e.RatingDate <= date
            && e.Action?.Equals("initiated", StringComparison.OrdinalIgnoreCase) == true
            && e.AnalystRank is <= 300);
    }

    private static float CountReiterationBuys(
        IReadOnlyList<AnalystEvent> events, DateOnly date, int days)
    {
        var cutoff = date.AddDays(-days);
        return events.Count(e =>
            e.RatingDate > cutoff && e.RatingDate <= date
            && e.Action?.Equals("reiterated", StringComparison.OrdinalIgnoreCase) == true
            && e.NewRating.Equals("buy", StringComparison.OrdinalIgnoreCase));
    }

    private static float WeightedPtRevision(
        IReadOnlyList<AnalystEvent> events, DateOnly date, int days)
    {
        var cutoff = date.AddDays(-days);
        var relevant = events
            .Where(e => e.RatingDate > cutoff && e.RatingDate <= date
                && e.PriceTarget.HasValue && e.PreviousPriceTarget.HasValue
                && e.PreviousPriceTarget.Value != 0)
            .ToList();
        if (relevant.Count == 0) return MlMissing.Value;

        var totalWeight = relevant.Sum(e => e.AnalystSuccessRate ?? 0.5);
        if (totalWeight == 0) return MlMissing.Value;

        var wtdRevision = relevant.Sum(e =>
        {
            var pct = (double)(e.PriceTarget!.Value - e.PreviousPriceTarget!.Value)
                    / (double)e.PreviousPriceTarget.Value;
            return pct * (e.AnalystSuccessRate ?? 0.5);
        });

        return (float)(wtdRevision / totalWeight);
    }

    private static float NetUpgradeSentiment(
        IReadOnlyList<AnalystEvent> events, DateOnly date, int days)
    {
        var cutoff = date.AddDays(-days);
        var relevant = events.Where(e => e.RatingDate > cutoff && e.RatingDate <= date).ToList();
        if (relevant.Count == 0) return MlMissing.Value;
        var up = relevant.Count(e => e.Action?.Equals("upgraded", StringComparison.OrdinalIgnoreCase) == true);
        var down = relevant.Count(e => e.Action?.Equals("downgraded", StringComparison.OrdinalIgnoreCase) == true);
        return (float)(up - down) / relevant.Count;
    }

    private static float HighConvictionScore(
        IReadOnlyList<AnalystEvent> events, DateOnly date, int days)
    {
        var cutoff = date.AddDays(-days);
        var relevant = events.Where(e =>
            e.RatingDate > cutoff && e.RatingDate <= date
            && e.AnalystRank is <= 200
            && e.AnalystSuccessRate.HasValue).ToList();
        if (relevant.Count == 0) return MlMissing.Value;
        return (float)relevant.Sum(e => e.AnalystSuccessRate!.Value);
    }

    private static float PtRevisionUpCount(
        IReadOnlyList<AnalystEvent> events, DateOnly date, int days)
    {
        var cutoff = date.AddDays(-days);
        return events.Count(e =>
            e.RatingDate > cutoff && e.RatingDate <= date
            && e.PriceTarget.HasValue && e.PreviousPriceTarget.HasValue
            && e.PriceTarget.Value > e.PreviousPriceTarget.Value);
    }

    // ── C helpers ─────────────────────────────────────────────────────────────

    private static float ConsensusBuyPctDelta(ConsensusWindow? now, ConsensusWindow? prior)
    {
        var bp0 = BuyPercent(now?.BuyCount, now?.HoldCount, now?.SellCount);
        var bp1 = BuyPercent(prior?.BuyCount, prior?.HoldCount, prior?.SellCount);
        return bp0 == MlMissing.Value || bp1 == MlMissing.Value ? MlMissing.Value : bp0 - bp1;
    }

    private static float SmartMoneyDiv(ConsensusWindow? all, ConsensusWindow? top)
    {
        var allPct = BuyPercent(all?.BuyCount, all?.HoldCount, all?.SellCount);
        var topPct = BuyPercent(top?.BuyCount, top?.HoldCount, top?.SellCount);
        return allPct == MlMissing.Value || topPct == MlMissing.Value ? MlMissing.Value : topPct - allPct;
    }

    private static float BuyPercent(int? buy, int? hold, int? sell)
    {
        var total = (buy ?? 0) + (hold ?? 0) + (sell ?? 0);
        return total > 0 ? (float)(buy ?? 0) / total : MlMissing.Value;
    }

    // ── D helpers ─────────────────────────────────────────────────────────────

    private static float InformativeCount(
        IReadOnlyList<InsiderEvent> events, DateOnly date, int days, string type)
    {
        var cutoff = date.AddDays(-days);
        return events.Count(e =>
            e.TransactionDate > cutoff && e.TransactionDate <= date
            && e.TransactionType.Equals(type, StringComparison.OrdinalIgnoreCase)
            && e.ActionType?.Contains("informative", StringComparison.OrdinalIgnoreCase) == true);
    }

    private static float NetInsider(IReadOnlyList<InsiderEvent> events, DateOnly date, int days)
    {
        var cutoff = date.AddDays(-days);
        var relevant = events.Where(e =>
            e.TransactionDate > cutoff && e.TransactionDate <= date
            && e.ActionType?.Contains("informative", StringComparison.OrdinalIgnoreCase) == true).ToList();
        if (relevant.Count == 0) return MlMissing.Value;
        var buys = relevant.Count(e => e.TransactionType.Equals("Buy", StringComparison.OrdinalIgnoreCase));
        var sells = relevant.Count(e => e.TransactionType.Equals("Sell", StringComparison.OrdinalIgnoreCase));
        return (float)(buys - sells) / relevant.Count;
    }

    private static float ClusterBuy(IReadOnlyList<InsiderEvent> events, DateOnly date, int days)
    {
        var cutoff = date.AddDays(-days);
        var buys = events.Count(e =>
            e.TransactionDate > cutoff && e.TransactionDate <= date
            && e.TransactionType.Equals("Buy", StringComparison.OrdinalIgnoreCase)
            && e.ActionType?.Contains("informative", StringComparison.OrdinalIgnoreCase) == true);
        return buys >= 3 ? 1f : 0f;
    }

    // ── E helpers ─────────────────────────────────────────────────────────────

    private static float OptionsDelta(OptionsSnapshot? now, OptionsSnapshot? prior)
    {
        if (now?.PutCallRatio is null || prior?.PutCallRatio is null) return MlMissing.Value;
        return (float)(now.PutCallRatio.Value - prior.PutCallRatio.Value);
    }

    private static float IvDelta(OptionsSnapshot? now, OptionsSnapshot? prior)
    {
        if (now?.ImpliedVolatility is null || prior?.ImpliedVolatility is null) return MlMissing.Value;
        return (float)(now.ImpliedVolatility.Value - prior.ImpliedVolatility.Value);
    }

    private static float CallSpike(OptionsSnapshot? now, IReadOnlyList<OptionsSnapshot> history)
    {
        if (now?.CallVolume is null || history.Count == 0) return MlMissing.Value;
        var avg = history.Where(o => o.CallVolume.HasValue)
                         .Select(o => (double)o.CallVolume!.Value)
                         .DefaultIfEmpty(0).Average();
        return avg > 0 ? (float)(now.CallVolume.Value / avg) : MlMissing.Value;
    }

    // ── F helpers ─────────────────────────────────────────────────────────────

    private static float HfHolderPct(HedgeFundSnapshot? now, HedgeFundSnapshot? prior)
    {
        if (now?.HoldersChange is null || prior?.TotalHolders is null || prior.TotalHolders == 0)
            return MlMissing.Value;
        return (float)now.HoldersChange.Value / prior.TotalHolders.Value;
    }

    private static float HfSharesPct(HedgeFundSnapshot? now, HedgeFundSnapshot? prior)
    {
        if (now?.SharesChange is null || prior?.TotalShares is null || prior.TotalShares == 0)
            return MlMissing.Value;
        return (float)now.SharesChange.Value / prior.TotalShares.Value;
    }

    private static float HfAccumulating(HedgeFundSnapshot? now)
        => now?.HoldersChange > 0 && now.SharesChange > 0 ? 1f : 0f;

    // ── I helpers ─────────────────────────────────────────────────────────────

    private static float PriceReturn(IReadOnlyList<DailyPrice> prices, DateOnly date, int days)
    {
        var now = prices.Where(p => p.Date <= date).OrderByDescending(p => p.Date).FirstOrDefault();
        var then = prices.Where(p => p.Date <= date.AddDays(-days)).OrderByDescending(p => p.Date).FirstOrDefault();
        if (now is null || then is null || then.Close == 0) return MlMissing.Value;
        return (float)((now.Close - then.Close) / then.Close);
    }

    private static float ComputeVolumeSpike(IReadOnlyList<DailyPrice> prices, DateOnly date)
    {
        var today = prices.FirstOrDefault(p => p.Date == date);
        if (today is null) return MlMissing.Value;
        var avg = prices.Where(p => p.Date < date).Select(p => (double)p.Volume).DefaultIfEmpty(0).Average();
        return avg > 0 ? (float)(today.Volume / avg) : MlMissing.Value;
    }

    private static float ComputePriceVsSma20(IReadOnlyList<DailyPrice> prices, DateOnly date)
    {
        var window = prices.Where(p => p.Date <= date).OrderByDescending(p => p.Date).Take(20).ToList();
        if (window.Count < 10) return MlMissing.Value; // need at least 10 days for a meaningful SMA
        var sma = (double)window.Average(p => p.Close);
        var price = (double)window[0].Close;
        return sma > 0 ? (float)((price - sma) / sma) : MlMissing.Value;
    }

    // ── Shared ────────────────────────────────────────────────────────────────

    private static float DaysUntil(DateOnly? target, DateOnly reference)
        => target.HasValue ? target.Value.DayNumber - reference.DayNumber : MlMissing.Value;

    private static float DaysSince(DateOnly? target, DateOnly reference)
        => target.HasValue ? reference.DayNumber - target.Value.DayNumber : MlMissing.Value;
}
