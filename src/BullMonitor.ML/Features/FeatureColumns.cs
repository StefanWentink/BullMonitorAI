using BullMonitor.ML.Data;

namespace BullMonitor.ML.Features;

/// <summary>
/// Named feature-column subsets for purpose-built models.
/// Each strategy returns one of these (or null for <see cref="All"/>) via <see cref="Labels.ILabelStrategy.FeatureColumns"/>.
/// </summary>
public static class FeatureColumns
{
    /// <summary>All 90 feature columns — used by general outperformer and penny models.</summary>
    public static readonly string[] All =
    [
        // B: analyst events
        nameof(MlFeatureVector.RankWtdBuyScore7D),
        nameof(MlFeatureVector.RankWtdSellScore7D),
        nameof(MlFeatureVector.RankWtdBuyScore14D),
        nameof(MlFeatureVector.RankWtdSellScore14D),
        nameof(MlFeatureVector.InitiationCount14D),
        nameof(MlFeatureVector.TopInitiationCount14D),
        nameof(MlFeatureVector.ReiterationBuyCount14D),
        nameof(MlFeatureVector.DowngradeCount14D),
        nameof(MlFeatureVector.WtdPtRevisionPct14D),
        nameof(MlFeatureVector.NetUpgradeSentiment14D),
        nameof(MlFeatureVector.HighConvictionScore14D),
        nameof(MlFeatureVector.PtRevisionUpCount30D),
        // C: consensus
        nameof(MlFeatureVector.AllBuyPctDelta14D),
        nameof(MlFeatureVector.TopBuyPctDelta14D),
        nameof(MlFeatureVector.SmartMoneyDivergence),
        nameof(MlFeatureVector.AllBuyCount),
        nameof(MlFeatureVector.AllHoldCount),
        nameof(MlFeatureVector.AllSellCount),
        nameof(MlFeatureVector.AllHoldPct),
        nameof(MlFeatureVector.AllSellPct),
        nameof(MlFeatureVector.AllTotalAnalysts),
        nameof(MlFeatureVector.TopBuyCount),
        nameof(MlFeatureVector.TopHoldCount),
        nameof(MlFeatureVector.TopSellCount),
        nameof(MlFeatureVector.TopHoldPct),
        nameof(MlFeatureVector.TopSellPct),
        nameof(MlFeatureVector.AllBuyPctDelta7D),
        nameof(MlFeatureVector.AllBuyPctDelta28D),
        nameof(MlFeatureVector.AllSellPctDelta14D),
        nameof(MlFeatureVector.AllHoldPctDelta14D),
        nameof(MlFeatureVector.TopBuyPctDelta28D),
        nameof(MlFeatureVector.ConsensusMomentum),
        // D: insider
        nameof(MlFeatureVector.InformativeBuys30D),
        nameof(MlFeatureVector.InformativeSells30D),
        nameof(MlFeatureVector.NetInsiderSentiment30D),
        nameof(MlFeatureVector.InsiderClusterBuy14D),
        nameof(MlFeatureVector.InformativeBuys90D),
        nameof(MlFeatureVector.NetInsiderSentiment90D),
        nameof(MlFeatureVector.RoleWtdInsiderBuyScore30D),
        nameof(MlFeatureVector.RoleWtdInsiderSellScore30D),
        // E: options
        nameof(MlFeatureVector.PutCallRatio),
        nameof(MlFeatureVector.PutCallRatioDelta5D),
        nameof(MlFeatureVector.PutCallRatioDelta14D),
        nameof(MlFeatureVector.ImpliedVolatility),
        nameof(MlFeatureVector.IvDelta5D),
        nameof(MlFeatureVector.IvDelta14D),
        nameof(MlFeatureVector.CallVolumeSpike),
        nameof(MlFeatureVector.TotalOptionsVolumeSpike),
        // F: hedge funds
        nameof(MlFeatureVector.HedgeFundHolderChangePct),
        nameof(MlFeatureVector.HedgeFundSharesChangePct),
        nameof(MlFeatureVector.IsHedgeFundAccumulating),
        nameof(MlFeatureVector.HfConsecutiveAccumulation),
        // G: earnings
        nameof(MlFeatureVector.LastEpsSurprisePct),
        nameof(MlFeatureVector.LastRevSurprisePct),
        nameof(MlFeatureVector.EpsBeatStreak),
        nameof(MlFeatureVector.RevBeatStreak),
        nameof(MlFeatureVector.DaysUntilEarnings),
        nameof(MlFeatureVector.DaysSinceEarnings),
        nameof(MlFeatureVector.AvgEpsSurprisePct3Q),
        nameof(MlFeatureVector.EarningsBothBeat),
        // H: dividend
        nameof(MlFeatureVector.DividendYield),
        nameof(MlFeatureVector.DaysToExDate),
        nameof(MlFeatureVector.DividendRaiseStreak),
        nameof(MlFeatureVector.IsSpecialDividend),
        // I: price momentum
        nameof(MlFeatureVector.Return5D),
        nameof(MlFeatureVector.Return7D),
        nameof(MlFeatureVector.Return10D),
        nameof(MlFeatureVector.Return14D),
        nameof(MlFeatureVector.Return20D),
        nameof(MlFeatureVector.VolumeSpike),
        nameof(MlFeatureVector.PriceVsSma20),
        nameof(MlFeatureVector.AccDistScore),
        nameof(MlFeatureVector.RsRating),
        nameof(MlFeatureVector.ReturnVsMarket7D),
        nameof(MlFeatureVector.ReturnVsMarket14D),
        nameof(MlFeatureVector.ReturnVsMarket28D),
        nameof(MlFeatureVector.ReturnVsSector7D),
        nameof(MlFeatureVector.ReturnVsSector14D),
        nameof(MlFeatureVector.ReturnVsSector28D),
        // J: signal momentum
        nameof(MlFeatureVector.BuyScoreMomentum),
        nameof(MlFeatureVector.PtRevisionAcceleration),
        nameof(MlFeatureVector.VolumeSpikeAcceleration),
        nameof(MlFeatureVector.RankWtdBuyScore28D),
        nameof(MlFeatureVector.RankWtdSellScore28D),
        // A: FINRA short interest
        nameof(MlFeatureVector.SiDaysToCover),
        nameof(MlFeatureVector.SiChangePercent),
        nameof(MlFeatureVector.SiMomentum),
        nameof(MlFeatureVector.SiConsecutiveIncreases),
        nameof(MlFeatureVector.SiSqueezeScore),
    ];

    /// <summary>
    /// Delta-acceleration features only — for the surge-detector model.
    /// Answers "did something CHANGE this week?" rather than "is this stock fundamentally good?".
    /// </summary>
    public static readonly string[] Momentum =
    [
        nameof(MlFeatureVector.RankWtdBuyScore7D),
        nameof(MlFeatureVector.BuyScoreMomentum),
        nameof(MlFeatureVector.AllBuyPctDelta7D),
        nameof(MlFeatureVector.AllBuyPctDelta14D),
        nameof(MlFeatureVector.AllBuyPctDelta28D),
        nameof(MlFeatureVector.AllSellPctDelta14D),
        nameof(MlFeatureVector.AllHoldPctDelta14D),
        nameof(MlFeatureVector.ConsensusMomentum),
        nameof(MlFeatureVector.TopBuyPctDelta14D),
        nameof(MlFeatureVector.TopBuyPctDelta28D),
        nameof(MlFeatureVector.WtdPtRevisionPct14D),
        nameof(MlFeatureVector.PtRevisionAcceleration),
        nameof(MlFeatureVector.PtRevisionUpCount30D),
        nameof(MlFeatureVector.PutCallRatioDelta5D),
        nameof(MlFeatureVector.PutCallRatioDelta14D),
        nameof(MlFeatureVector.IvDelta5D),
        nameof(MlFeatureVector.IvDelta14D),
        nameof(MlFeatureVector.CallVolumeSpike),
        nameof(MlFeatureVector.TotalOptionsVolumeSpike),
        nameof(MlFeatureVector.InsiderClusterBuy14D),
        nameof(MlFeatureVector.NetInsiderSentiment30D),
        nameof(MlFeatureVector.RoleWtdInsiderBuyScore30D),
        nameof(MlFeatureVector.SiMomentum),
        nameof(MlFeatureVector.SiChangePercent),
        nameof(MlFeatureVector.SiSqueezeScore),
        nameof(MlFeatureVector.VolumeSpikeAcceleration),
        nameof(MlFeatureVector.VolumeSpike),
        nameof(MlFeatureVector.Return7D),
        nameof(MlFeatureVector.ReturnVsMarket7D),
        nameof(MlFeatureVector.ReturnVsMarket14D),
        nameof(MlFeatureVector.HfConsecutiveAccumulation),
        nameof(MlFeatureVector.SmartMoneyDivergence),
    ];

    /// <summary>
    /// Earnings and analyst quality features — for the earnings-catalyst model.
    /// Only applied to rows where an earnings event is expected within 21 days.
    /// </summary>
    public static readonly string[] EarningsCatalyst =
    [
        nameof(MlFeatureVector.DaysUntilEarnings),
        nameof(MlFeatureVector.DaysSinceEarnings),
        nameof(MlFeatureVector.LastEpsSurprisePct),
        nameof(MlFeatureVector.LastRevSurprisePct),
        nameof(MlFeatureVector.EpsBeatStreak),
        nameof(MlFeatureVector.RevBeatStreak),
        nameof(MlFeatureVector.AvgEpsSurprisePct3Q),
        nameof(MlFeatureVector.EarningsBothBeat),
        nameof(MlFeatureVector.RankWtdBuyScore7D),
        nameof(MlFeatureVector.RankWtdBuyScore14D),
        nameof(MlFeatureVector.TopInitiationCount14D),
        nameof(MlFeatureVector.HighConvictionScore14D),
        nameof(MlFeatureVector.NetUpgradeSentiment14D),
        nameof(MlFeatureVector.WtdPtRevisionPct14D),
        nameof(MlFeatureVector.InsiderClusterBuy14D),
        nameof(MlFeatureVector.AllBuyPctDelta14D),
        nameof(MlFeatureVector.AllBuyCount),
        nameof(MlFeatureVector.AllSellCount),
        nameof(MlFeatureVector.AllTotalAnalysts),
        nameof(MlFeatureVector.SmartMoneyDivergence),
        nameof(MlFeatureVector.PutCallRatio),
        nameof(MlFeatureVector.PutCallRatioDelta5D),
        nameof(MlFeatureVector.CallVolumeSpike),
        nameof(MlFeatureVector.ImpliedVolatility),
        nameof(MlFeatureVector.IvDelta5D),
        nameof(MlFeatureVector.Return7D),
        nameof(MlFeatureVector.PriceVsSma20),
        nameof(MlFeatureVector.VolumeSpike),
        nameof(MlFeatureVector.ReturnVsMarket7D),
    ];

    /// <summary>
    /// Short-squeeze and options pressure features.
    /// Only applied to rows where DaysToCover ≥ 3 (meaningful short pressure exists).
    /// </summary>
    public static readonly string[] Squeeze =
    [
        nameof(MlFeatureVector.SiDaysToCover),
        nameof(MlFeatureVector.SiChangePercent),
        nameof(MlFeatureVector.SiMomentum),
        nameof(MlFeatureVector.SiConsecutiveIncreases),
        nameof(MlFeatureVector.SiSqueezeScore),
        nameof(MlFeatureVector.PutCallRatio),
        nameof(MlFeatureVector.PutCallRatioDelta5D),
        nameof(MlFeatureVector.PutCallRatioDelta14D),
        nameof(MlFeatureVector.ImpliedVolatility),
        nameof(MlFeatureVector.IvDelta5D),
        nameof(MlFeatureVector.IvDelta14D),
        nameof(MlFeatureVector.CallVolumeSpike),
        nameof(MlFeatureVector.TotalOptionsVolumeSpike),
        nameof(MlFeatureVector.VolumeSpike),
        nameof(MlFeatureVector.VolumeSpikeAcceleration),
        nameof(MlFeatureVector.Return5D),
        nameof(MlFeatureVector.Return7D),
        nameof(MlFeatureVector.Return10D),
        nameof(MlFeatureVector.ReturnVsMarket7D),
        nameof(MlFeatureVector.InsiderClusterBuy14D),
        nameof(MlFeatureVector.NetInsiderSentiment30D),
        nameof(MlFeatureVector.AccDistScore),
    ];
}
