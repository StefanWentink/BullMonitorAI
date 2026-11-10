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
            TopBuyPctDelta14D = ConsensusBuyPctDelta(row.ConsensusTopNow, row.ConsensusTopMinus14D),
            SmartMoneyDivergence = SmartMoneyDiv(row.ConsensusNow, row.ConsensusTopNow),

            // ── D: insider events ─────────────────────────────────────────────
            InformativeBuys30D = InformativeCount(row.InsiderEvents, row.SnapshotDate, 30, "Buy"),
            InformativeSells30D = InformativeCount(row.InsiderEvents, row.SnapshotDate, 30, "Sell"),
            NetInsiderSentiment30D = NetInsider(row.InsiderEvents, row.SnapshotDate, 30),
            InsiderClusterBuy14D = ClusterBuy(row.InsiderEvents, row.SnapshotDate, 14),
            InformativeBuys90D = InformativeCount(row.InsiderEvents, row.SnapshotDate, 90, "Buy"),
            NetInsiderSentiment90D = NetInsider(row.InsiderEvents, row.SnapshotDate, 90),
            RoleWtdInsiderBuyScore30D = RoleWeightedInsiderScore(row.InsiderEvents, row.SnapshotDate, 30, "Buy"),
            RoleWtdInsiderSellScore30D = RoleWeightedInsiderScore(row.InsiderEvents, row.SnapshotDate, 30, "Sell"),

            // ── E: options ────────────────────────────────────────────────────
            PutCallRatio = MlMissing.From(row.Options?.PutCallRatio),
            PutCallRatioDelta5D = OptionsDelta(row.Options, row.OptionsMinus5D),
            ImpliedVolatility = MlMissing.From(row.Options?.ImpliedVolatility),
            IvDelta5D = IvDelta(row.Options, row.OptionsMinus5D),
            CallVolumeSpike = CallSpike(row.Options, row.OptionsLast20D),
            TotalOptionsVolumeSpike = TotalOptionsVolSpike(row.Options, row.OptionsLast20D),

            // ── F: hedge funds ────────────────────────────────────────────────
            HedgeFundHolderChangePct = HfHolderPct(row.HedgeFundHistory),
            HedgeFundSharesChangePct = HfSharesPct(row.HedgeFundHistory),
            IsHedgeFundAccumulating = HfAccumulating(row.HedgeFundHistory),
            HfConsecutiveAccumulation = HfConsecutiveAccumulationCount(row.HedgeFundHistory),

            // ── G: earnings ───────────────────────────────────────────────────
            LastEpsSurprisePct = MlMissing.From(row.Earnings.LastEpsSurprisePct),
            LastRevSurprisePct = MlMissing.From(row.Earnings.LastRevSurprisePct),
            EpsBeatStreak = row.Earnings.EpsBeatStreak,
            RevBeatStreak = row.Earnings.RevBeatStreak,
            DaysUntilEarnings = DaysUntil(row.Earnings.NextExpectedDate, row.SnapshotDate),
            DaysSinceEarnings = DaysSince(row.Earnings.LastReportedDate, row.SnapshotDate),
            AvgEpsSurprisePct3Q = MlMissing.From(row.Earnings.AvgEpsSurprisePct3Q),
            EarningsBothBeat = row.Earnings.EarningsBothBeat ? 1f : 0f,

            // ── H: dividend ───────────────────────────────────────────────────
            DividendYield = MlMissing.From(row.Dividend?.Yield),
            DaysToExDate = DaysUntil(row.Dividend?.NextExDate, row.SnapshotDate),
            DividendRaiseStreak = row.Dividend is null ? MlMissing.Value : row.Dividend.RaiseStreakCount,
            IsSpecialDividend = row.Dividend is null ? MlMissing.Value : (row.Dividend.IsSpecialDividend ? 1f : 0f),

            // ── I: price momentum ─────────────────────────────────────────────
            Return5D = PriceReturn(row.Prices30D, row.SnapshotDate, 5),
            Return10D = PriceReturn(row.Prices30D, row.SnapshotDate, 10),
            Return20D = PriceReturn(row.Prices30D, row.SnapshotDate, 20),
            VolumeSpike = ComputeVolumeSpike(row.Prices30D, row.SnapshotDate),
            PriceVsSma20 = ComputePriceVsSma20(row.Prices30D, row.SnapshotDate),
            RsRating = MlMissing.From(row.RsRating),
            Return7D = PriceReturn(row.Prices30D, row.SnapshotDate, 7),
            Return14D = PriceReturn(row.Prices30D, row.SnapshotDate, 14),
            AccDistScore = ComputeAccDistScore(row.Prices30D, row.SnapshotDate),

            // ── A: FINRA Short Interest (bi-weekly, available since 2017) ──────
            SiDaysToCover = SiMostRecentFloat(row.ShortInterestHistory, si => (double?)si.DaysToCover),
            SiChangePercent = SiMostRecentFloat(row.ShortInterestHistory, si => (double?)si.ChangePercent),
            SiMomentum = SiMomentumScore(row.ShortInterestHistory),
            SiConsecutiveIncreases = SiConsecutiveIncreasesCount(row.ShortInterestHistory),
            SiSqueezeScore = SiComputeSqueezeScore(row.ShortInterestHistory),

            // ── C expansion: full consensus picture ───────────────────────────
            AllBuyCount        = row.ConsensusNow is null ? MlMissing.Value : row.ConsensusNow.BuyCount,
            AllHoldCount       = row.ConsensusNow is null ? MlMissing.Value : row.ConsensusNow.HoldCount,
            AllSellCount       = row.ConsensusNow is null ? MlMissing.Value : row.ConsensusNow.SellCount,
            AllHoldPct         = HoldPercent(row.ConsensusNow),
            AllSellPct         = SellPercent(row.ConsensusNow),
            AllTotalAnalysts   = TotalAnalysts(row.ConsensusNow),
            TopBuyCount        = row.ConsensusTopNow is null ? MlMissing.Value : row.ConsensusTopNow.BuyCount,
            TopHoldCount       = row.ConsensusTopNow is null ? MlMissing.Value : row.ConsensusTopNow.HoldCount,
            TopSellCount       = row.ConsensusTopNow is null ? MlMissing.Value : row.ConsensusTopNow.SellCount,
            TopHoldPct         = HoldPercent(row.ConsensusTopNow),
            TopSellPct         = SellPercent(row.ConsensusTopNow),
            AllBuyPctDelta7D   = ConsensusBuyPctDelta(row.ConsensusNow, row.ConsensusMinus7D),
            AllBuyPctDelta28D  = ConsensusBuyPctDelta(row.ConsensusNow, row.ConsensusMinus28D),
            AllSellPctDelta14D = ConsensusSellPctDelta(row.ConsensusNow, row.ConsensusMinus14D),
            AllHoldPctDelta14D = ConsensusHoldPctDelta(row.ConsensusNow, row.ConsensusMinus14D),
            TopBuyPctDelta28D  = ConsensusBuyPctDelta(row.ConsensusTopNow, row.ConsensusTopMinus14D),
            ConsensusMomentum  = ConsensusAcceleration(row.ConsensusNow, row.ConsensusMinus7D, row.ConsensusMinus28D),

            // ── I expansion: market/sector relative returns ───────────────────
            ReturnVsMarket7D   = RelativeReturn(row.Prices30D, row.SpyPrices, row.SnapshotDate, 7),
            ReturnVsMarket14D  = RelativeReturn(row.Prices30D, row.SpyPrices, row.SnapshotDate, 14),
            ReturnVsMarket28D  = RelativeReturn(row.Prices30D, row.SpyPrices, row.SnapshotDate, 28),
            ReturnVsSector7D   = RelativeReturn(row.Prices30D, row.SectorPrices, row.SnapshotDate, 7),
            ReturnVsSector14D  = RelativeReturn(row.Prices30D, row.SectorPrices, row.SnapshotDate, 14),
            ReturnVsSector28D  = RelativeReturn(row.Prices30D, row.SectorPrices, row.SnapshotDate, 28),

            // ── J: signal momentum ────────────────────────────────────────────
            BuyScoreMomentum       = BuyScoreAcceleration(row.AnalystEvents, row.SnapshotDate),
            PtRevisionAcceleration = PtRevisionDelta(row.AnalystEvents, row.SnapshotDate),
            VolumeSpikeAcceleration = VolumeAcceleration(row.Prices30D, row.SnapshotDate),
            RankWtdBuyScore28D     = RankWeightedScore(row.AnalystEvents, row.SnapshotDate, 28, isBuy: true),
            RankWtdSellScore28D    = RankWeightedScore(row.AnalystEvents, row.SnapshotDate, 28, isBuy: false),

            // ── E expansion: 14D options deltas ───────────────────────────────
            PutCallRatioDelta14D = OptionsDelta(row.Options, row.OptionsMinus14D),
            IvDelta14D           = IvDelta(row.Options, row.OptionsMinus14D),

            // ── K: market/sector regime context ───────────────────────────────
            // Absolute benchmark returns — gives the model bull/bear market context.
            SpyReturn14D    = BenchmarkReturn(row.SpyPrices,    row.SnapshotDate, 14),
            SpyReturn28D    = BenchmarkReturn(row.SpyPrices,    row.SnapshotDate, 28),
            SectorReturn14D = BenchmarkReturn(row.SectorPrices, row.SnapshotDate, 14),
            SectorReturn28D = BenchmarkReturn(row.SectorPrices, row.SnapshotDate, 28),

            // ── G expansion: EPS surprise trajectory ──────────────────────────
            EpsSurpriseSlopeQ3 = MlMissing.From(row.Earnings.EpsSurpriseSlopeQ3),

            // ── L: multi-signal confluence ─────────────────────────────────────
            BullishConfluenceCount = ComputeBullishConfluence(row),

            // ── M: volatility, sector momentum, extended insider sentiment ────────────────────
            VolatileAtr = ComputeVolatileAtr(row.Prices30D, row.SnapshotDate),
            VolatilitySpike = ComputeVolatilitySpike(row.Prices30D, row.SnapshotDate),
            SectorMomentum28D = ComputeSectorMomentum28D(row.SectorPrices, row.SpyPrices, row.SnapshotDate),
            NetInsiderSentiment30DExtended = ComputeNetInsiderSentiment30DExtended(row.InsiderEvents, row.SnapshotDate),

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

    private static float HfHolderPct(IReadOnlyList<HedgeFundSnapshot> history)
    {
        var now = history.Count > 0 ? history[0] : null;
        var prior = history.Count > 1 ? history[1] : null;
        if (now?.HoldersChange is null || prior?.TotalHolders is null || prior.TotalHolders == 0)
            return MlMissing.Value;
        return (float)now.HoldersChange.Value / prior.TotalHolders.Value;
    }

    private static float HfSharesPct(IReadOnlyList<HedgeFundSnapshot> history)
    {
        var now = history.Count > 0 ? history[0] : null;
        var prior = history.Count > 1 ? history[1] : null;
        if (now?.SharesChange is null || prior?.TotalShares is null || prior.TotalShares == 0)
            return MlMissing.Value;
        return (float)now.SharesChange.Value / prior.TotalShares.Value;
    }

    private static float HfAccumulating(IReadOnlyList<HedgeFundSnapshot> history)
    {
        var now = history.Count > 0 ? history[0] : null;
        return now?.HoldersChange > 0 && now.SharesChange > 0 ? 1f : 0f;
    }

    private static float HfConsecutiveAccumulationCount(IReadOnlyList<HedgeFundSnapshot> history)
    {
        if (history.Count == 0) return MlMissing.Value;
        var streak = 0;
        foreach (var h in history)
        {
            if (h.HoldersChange > 0 && h.SharesChange > 0) streak++;
            else break;
        }
        return streak;
    }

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

    // ── D additional helpers: role-weighted insider scoring ───────────────────

    /// <summary>
    /// Each informative transaction contributes roleWeight × exp(-daysSince / 45).
    /// 45-day half-life reflects that insiders plan trades weeks in advance.
    /// </summary>
    private static float RoleWeightedInsiderScore(
        IReadOnlyList<InsiderEvent> events, DateOnly date, int days, string type)
    {
        var cutoff = date.AddDays(-days);
        var relevant = events.Where(e =>
            e.TransactionDate > cutoff && e.TransactionDate <= date
            && e.TransactionType.Equals(type, StringComparison.OrdinalIgnoreCase)
            && e.ActionType?.Contains("informative", StringComparison.OrdinalIgnoreCase) == true).ToList();
        if (relevant.Count == 0) return MlMissing.Value;
        return (float)relevant.Sum(e =>
        {
            var daysSince = date.DayNumber - e.TransactionDate.DayNumber;
            var recencyDecay = Math.Exp(-daysSince / 45.0);
            return InsiderRoleWeight(e.InsiderRole) * recencyDecay;
        });
    }

    private static double InsiderRoleWeight(string? role)
    {
        var r = role?.ToUpperInvariant() ?? string.Empty;
        if (r.Contains("CEO") || r.Contains("CHIEF EXECUTIVE")) return 3.0;
        if (r.Contains("CFO") || r.Contains("CHIEF FINANCIAL")) return 2.5;
        if (r.Contains("CHIEF")) return 2.0;
        if (r.Contains("10%") || r.Contains("TEN PERCENT")) return 2.0;
        if (r.Contains("DIRECTOR")) return 1.5;
        return 1.0;
    }

    // ── E additional helper: total options volume ─────────────────────────────

    private static float TotalOptionsVolSpike(OptionsSnapshot? now, IReadOnlyList<OptionsSnapshot> history)
    {
        if (now is null) return MlMissing.Value;
        var nowTotal = (now.CallVolume ?? 0L) + (now.PutVolume ?? 0L);
        if (nowTotal == 0) return MlMissing.Value;
        var avgTotal = history.Select(o => (double)((o.CallVolume ?? 0L) + (o.PutVolume ?? 0L)))
                              .DefaultIfEmpty(0).Average();
        return avgTotal > 0 ? (float)(nowTotal / avgTotal) : MlMissing.Value;
    }

    // ── I additional helpers ──────────────────────────────────────────────────

    /// <summary>
    /// Volume-weighted accumulation/distribution over last 20 trading days.
    /// Up-days contribute positive volume; down-days negative. Result normalised to [-1, +1].
    /// </summary>
    private static float ComputeAccDistScore(IReadOnlyList<DailyPrice> prices, DateOnly date)
    {
        var window = prices.Where(p => p.Date <= date).OrderByDescending(p => p.Date).Take(20).ToList();
        if (window.Count < 5) return MlMissing.Value;
        var totalVol = window.Sum(p => (double)p.Volume);
        if (totalVol == 0) return MlMissing.Value;
        var adFlow = 0.0;
        for (var i = 0; i < window.Count - 1; i++)
        {
            var sign = window[i].Close >= window[i + 1].Close ? 1.0 : -1.0;
            adFlow += sign * (double)window[i].Volume;
        }
        return (float)(adFlow / totalVol);
    }

    // ── C expansion helpers ───────────────────────────────────────────────────

    private static float HoldPercent(ConsensusWindow? w)
    {
        var total = (w?.BuyCount ?? 0) + (w?.HoldCount ?? 0) + (w?.SellCount ?? 0);
        return total > 0 ? (float)(w?.HoldCount ?? 0) / total : MlMissing.Value;
    }

    private static float SellPercent(ConsensusWindow? w)
    {
        var total = (w?.BuyCount ?? 0) + (w?.HoldCount ?? 0) + (w?.SellCount ?? 0);
        return total > 0 ? (float)(w?.SellCount ?? 0) / total : MlMissing.Value;
    }

    private static float TotalAnalysts(ConsensusWindow? w)
        => w is null ? MlMissing.Value : w.BuyCount + w.HoldCount + w.SellCount;

    private static float ConsensusSellPctDelta(ConsensusWindow? now, ConsensusWindow? prior)
    {
        var s0 = SellPercent(now);
        var s1 = SellPercent(prior);
        return s0 == MlMissing.Value || s1 == MlMissing.Value ? MlMissing.Value : s0 - s1;
    }

    private static float ConsensusHoldPctDelta(ConsensusWindow? now, ConsensusWindow? prior)
    {
        var h0 = HoldPercent(now);
        var h1 = HoldPercent(prior);
        return h0 == MlMissing.Value || h1 == MlMissing.Value ? MlMissing.Value : h0 - h1;
    }

    /// <summary>
    /// Consensus acceleration: 7D buy-% delta minus ¼ of 28D delta.
    /// Positive = buy% is rising faster than the background trend.
    /// </summary>
    private static float ConsensusAcceleration(
        ConsensusWindow? now, ConsensusWindow? minus7, ConsensusWindow? minus28)
    {
        var d7  = ConsensusBuyPctDelta(now, minus7);
        var d28 = ConsensusBuyPctDelta(now, minus28);
        if (d7 == MlMissing.Value || d28 == MlMissing.Value) return MlMissing.Value;
        return d7 - (d28 / 4f);
    }

    // ── I expansion helpers ───────────────────────────────────────────────────

    private static float RelativeReturn(
        IReadOnlyList<DailyPrice> stockPrices,
        IReadOnlyList<DailyPrice> benchmarkPrices,
        DateOnly date, int days)
    {
        var stockRet = PriceReturn(stockPrices, date, days);
        var benchRet = PriceReturn(benchmarkPrices, date, days);
        if (stockRet == MlMissing.Value || benchRet == MlMissing.Value) return MlMissing.Value;
        return stockRet - benchRet;
    }

    // ── J helpers ─────────────────────────────────────────────────────────────

    private static float BuyScoreAcceleration(IReadOnlyList<AnalystEvent> events, DateOnly date)
    {
        var score7  = RankWeightedScore(events, date, 7,  isBuy: true);
        var score14 = RankWeightedScore(events, date, 14, isBuy: true);
        if (score7 == MlMissing.Value || score14 == MlMissing.Value) return MlMissing.Value;
        if (score14 == 0) return score7 > 0 ? 1f : 0f;
        return (score7 / score14) - 1f; // positive = this week stronger than 14D baseline
    }

    private static float PtRevisionDelta(IReadOnlyList<AnalystEvent> events, DateOnly date)
    {
        var r7  = WeightedPtRevision(events, date, 7);
        var r14 = WeightedPtRevision(events, date, 14);
        if (r7 == MlMissing.Value || r14 == MlMissing.Value) return MlMissing.Value;
        return r7 - r14; // positive = PT revisions accelerating this week
    }

    private static float VolumeAcceleration(IReadOnlyList<DailyPrice> prices, DateOnly date)
    {
        var recent = prices
            .Where(p => p.Date <= date && p.Date > date.AddDays(-5))
            .Select(p => (double)p.Volume).DefaultIfEmpty(0).Average();
        var prior = prices
            .Where(p => p.Date <= date.AddDays(-5) && p.Date > date.AddDays(-10))
            .Select(p => (double)p.Volume).DefaultIfEmpty(0).Average();
        if (prior <= 0) return MlMissing.Value;
        return (float)(recent / prior - 1.0); // positive = volume picking up
    }

    // ── A helpers: FINRA Short Interest ───────────────────────────────────────

    private static float SiMostRecentFloat(
        IReadOnlyList<ShortInterestEvent> history,
        Func<ShortInterestEvent, double?> selector)
        => history.Count > 0 ? MlMissing.From(selector(history[0])) : MlMissing.Value;

    /// <summary>Sum of sign(ΔSI) for last 3 settlement cycles. Range −3 to +3.
    /// Negative = sustained bearish short-building; positive = sustained covering.</summary>
    private static float SiMomentumScore(IReadOnlyList<ShortInterestEvent> history)
    {
        if (history.Count < 2) return MlMissing.Value;
        return (float)history.Take(3).Sum(si => Math.Sign((double)(si.ChangePercent ?? 0m)));
    }

    private static float SiConsecutiveIncreasesCount(IReadOnlyList<ShortInterestEvent> history)
    {
        if (history.Count == 0) return MlMissing.Value;
        var streak = 0;
        foreach (var si in history)
        {
            if (si.ChangePercent > 0) streak++;
            else break;
        }
        return streak;
    }

    /// <summary>DTC × direction multiplier. Positive = high DTC + shorts covering (squeeze setup);
    /// negative = high DTC + shorts adding (bearish momentum).</summary>
    private static float SiComputeSqueezeScore(IReadOnlyList<ShortInterestEvent> history)
    {
        if (history.Count == 0) return MlMissing.Value;
        var most = history[0];
        if (most.DaysToCover is null) return MlMissing.Value;
        var direction = most.ChangePercent < 0 ? 1.0 : most.ChangePercent > 0 ? -0.5 : 0.0;
        return (float)((double)most.DaysToCover.Value * direction);
    }

    // ── K: benchmark absolute return ─────────────────────────────────────────

    /// <summary>
    /// Absolute return of a benchmark price series over <paramref name="days"/> before <paramref name="date"/>.
    /// Returns <see cref="MlMissing.Value"/> when the benchmark has no price data for the window.
    /// </summary>
    private static float BenchmarkReturn(IReadOnlyList<DailyPrice> prices, DateOnly date, int days)
    {
        if (prices.Count == 0) return MlMissing.Value;

        var end   = prices.Where(p => p.Date <= date)            .OrderByDescending(p => p.Date).FirstOrDefault();
        var start = prices.Where(p => p.Date <= date.AddDays(-days)).OrderByDescending(p => p.Date).FirstOrDefault();

        if (end is null || start is null || start.Close == 0) return MlMissing.Value;
        return (float)((double)(end.Close - start.Close) / (double)start.Close);
    }

    // ── L: multi-signal confluence ────────────────────────────────────────────

    /// <summary>
    /// Counts how many of the 5 independent bullish signals are firing simultaneously.
    /// Uses already-computed raw inputs to avoid re-aggregating events.
    /// </summary>
    private static float ComputeBullishConfluence(MlRawTrainingRow row)
    {
        var count = 0;

        // (1) Analyst buy pressure accelerating this week
        var buyNow  = RankWeightedScore(row.AnalystEvents, row.SnapshotDate, 7,  isBuy: true);
        var buyPrev = RankWeightedScore(row.AnalystEvents, row.SnapshotDate, 14, isBuy: true);
        if (buyNow != MlMissing.Value && buyPrev != MlMissing.Value && buyPrev > 0 && buyNow > buyPrev)
            count++;

        // (2) Consensus buy% improving vs 14D ago
        var cDelta = ConsensusBuyPctDelta(row.ConsensusNow, row.ConsensusMinus14D);
        if (cDelta != MlMissing.Value && cDelta > 0) count++;

        // (3) Options call bias growing (PCR falling)
        var pcrDelta = OptionsDelta(row.Options, row.OptionsMinus5D);
        if (pcrDelta != MlMissing.Value && pcrDelta < 0) count++;

        // (4) Positive price return vs market last 14D
        var retVsMarket = RelativeReturn(row.Prices30D, row.SpyPrices, row.SnapshotDate, 14);
        if (retVsMarket != MlMissing.Value && retVsMarket > 0) count++;

        // (5) Short interest declining
        if (row.ShortInterestHistory.Count > 0 && row.ShortInterestHistory[0].ChangePercent < 0)
            count++;

        return count;
    }

    // ───────────────────────────────────────────────────────────────────────────────────────
    // M: volatility, sector momentum, and extended insider sentiment
    // ───────────────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Compute volatility as coefficient of variation of returns.
    /// Uses 14 days of close prices to estimate realized volatility.
    /// Returns missing value if fewer than 5 bars available.
    /// </summary>
    private static float ComputeVolatileAtr(IReadOnlyList<DailyPrice> prices, DateOnly date)
    {
        if (prices.Count < 5) return MlMissing.Value;

        var sortedPrices = prices.Where(p => p.Date <= date)
            .OrderBy(p => p.Date)
            .TakeLast(14)
            .ToList();

        if (sortedPrices.Count < 2) return MlMissing.Value;

        var returns = new List<double>();
        for (int i = 1; i < sortedPrices.Count; i++)
        {
            var prevClose = (double)sortedPrices[i - 1].Close;
            var currClose = (double)sortedPrices[i].Close;
            if (prevClose > 0)
            {
                var dailyReturn = (currClose - prevClose) / prevClose;
                returns.Add(dailyReturn);
            }
        }

        if (returns.Count < 2) return MlMissing.Value;

        var mean = returns.Average();
        var variance = returns.Sum(r => Math.Pow(r - mean, 2)) / returns.Count;
        var stdDev = Math.Sqrt(variance);

        return (float)stdDev;
    }

    /// <summary>
    /// Compute volatility expansion: (recent 5D volatility / baseline 20D volatility).
    /// A spike > 1.0 indicates current volatility above recent baseline.
    /// Uses coefficient of variation of close-to-close returns.
    /// </summary>
    private static float ComputeVolatilitySpike(IReadOnlyList<DailyPrice> prices, DateOnly date)
    {
        if (prices.Count < 20) return MlMissing.Value;

        var sortedPrices = prices.Where(p => p.Date <= date)
            .OrderBy(p => p.Date)
            .ToList();

        if (sortedPrices.Count < 20) return MlMissing.Value;

        // Recent volatility: last 5 trading days
        var recent5 = sortedPrices.TakeLast(5).ToList();
        var recentReturns = new List<double>();
        for (int i = 1; i < recent5.Count; i++)
        {
            var prevClose = (double)recent5[i - 1].Close;
            var currClose = (double)recent5[i].Close;
            if (prevClose > 0)
            {
                var ret = (currClose - prevClose) / prevClose;
                recentReturns.Add(ret);
            }
        }

        if (recentReturns.Count < 1) return MlMissing.Value;

        var recentMean = recentReturns.Average();
        var recentVar = recentReturns.Sum(r => Math.Pow(r - recentMean, 2)) / recentReturns.Count;
        var recentVol = Math.Sqrt(recentVar);

        // Baseline volatility: 20 trading days
        var baseline20 = sortedPrices.TakeLast(20).ToList();
        var baselineReturns = new List<double>();
        for (int i = 1; i < baseline20.Count; i++)
        {
            var prevClose = (double)baseline20[i - 1].Close;
            var currClose = (double)baseline20[i].Close;
            if (prevClose > 0)
            {
                var ret = (currClose - prevClose) / prevClose;
                baselineReturns.Add(ret);
            }
        }

        if (baselineReturns.Count < 2) return MlMissing.Value;

        var baselineMean = baselineReturns.Average();
        var baselineVar = baselineReturns.Sum(r => Math.Pow(r - baselineMean, 2)) / baselineReturns.Count;
        var baselineVol = Math.Sqrt(baselineVar);

        if (baselineVol == 0 || baselineVol < 0.0001) return MlMissing.Value;

        return (float)(recentVol / baselineVol);
    }

    /// <summary>
    /// Compute sector momentum relative to market (sector 28D return minus market 28D return).
    /// Isolates sector alpha independent of broad market trend.
    /// </summary>
    private static float ComputeSectorMomentum28D(
        IReadOnlyList<DailyPrice> sectorPrices, 
        IReadOnlyList<DailyPrice> spyPrices, 
        DateOnly date)
    {
        var sectorRet = BenchmarkReturn(sectorPrices, date, 28);
        var spyRet = BenchmarkReturn(spyPrices, date, 28);

        if (sectorRet == MlMissing.Value || spyRet == MlMissing.Value)
            return MlMissing.Value;

        return sectorRet - spyRet;
    }

    /// <summary>
    /// Net insider sentiment extended: recency-weighted insider buy/sell tally over 14 days.
    /// Enhances the existing 30D NET insider metric by focusing on recent positioning.
    /// Score = (weighted buys - weighted sells) / (weighted buys + weighted sells)
    /// where recency decay = exp(-daysSinceEvent / 7.0).
    /// </summary>
    private static float ComputeNetInsiderSentiment30DExtended(
        IReadOnlyList<InsiderEvent> events, 
        DateOnly date)
    {
        var cutoff = date.AddDays(-14);
        var relevant = events.Where(e => e.TransactionDate > cutoff && e.TransactionDate <= date).ToList();

        if (relevant.Count == 0) return MlMissing.Value;

        var buyWeight = 0.0;
        var sellWeight = 0.0;

        foreach (var evt in relevant)
        {
            var daysSince = (date.DayNumber - evt.TransactionDate.DayNumber);
            var recencyDecay = Math.Exp(-daysSince / 7.0);

            var weight = recencyDecay;
            if (evt.TransactionType.Equals("Buy", StringComparison.OrdinalIgnoreCase))
                buyWeight += weight;
            else if (evt.TransactionType.Equals("Sell", StringComparison.OrdinalIgnoreCase))
                sellWeight += weight;
        }

        var total = buyWeight + sellWeight;
        if (total == 0) return MlMissing.Value;

        return (float)((buyWeight - sellWeight) / total);
    }
}
