using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Configuration;
using BullMonitor.Data.Analysis.Models;

namespace BullMonitor.Data.Analysis.Services;

/// <summary>
/// Factor Ring engine — 4 pillars + 4 bridges + ForwardMomentumScore.
/// <para>
/// Runs when <see cref="StockAnalysisOptions.UseRingEngine"/> is <see langword="true"/>,
/// alongside the legacy engine for comparison.  Both are pure static/stateless.
/// </para>
/// Architecture (scoring-engine.md):
/// <code>
///         MOMENTUM (P1)
///        /               \
///  [Smart Money]     [Value Catalyst]
///       /                     \
/// CONVICTION (P2)           QUALITY (P4)
///       \                     /
///  [Estimate Engine]  [Compounding Quality]
///          \               /
///           GROWTH (P3)
/// </code>
/// Pillars weight 2.0, bridges weight 1.25.
/// ConvictionScore = OverallRingScore × 0.40 + ForwardMomentumScore × 0.60.
/// </summary>
internal static class FactorRingEngine
{
    internal static RingScoreResult Compute(StockAnalysisData data, StockAnalysisOptions options)
    {
        var momentum           = ComputeMomentumPillar(data, options);
        var conviction         = ComputeConvictionPillar(data, options);
        var growth             = ComputeGrowthPillar(data, options);
        var quality            = ComputeQualityPillar(data, options);
        var smartMoney         = ComputeSmartMoneyBridge(data, options);
        var estimateEngine     = ComputeEstimateEngineBridge(data, options);
        var compoundingQuality = ComputeCompoundingQualityBridge(data, options);
        var valueCatalyst      = ComputeValueCatalystBridge(data, options);

        var overallRing = ComputeOverallRingScore(
            momentum, smartMoney, conviction, estimateEngine,
            growth, compoundingQuality, quality, valueCatalyst, options);

        var (forwardMomentum, activeSignals, convergencePremium) =
            ComputeForwardMomentumScore(data, options);

        double? convictionScore = null;
        if (overallRing?.Score is double ring && forwardMomentum?.Score is double fwd)
            convictionScore = Math.Round(ring * options.ConvictionRingWeight + fwd * options.ConvictionForwardWeight, 1);
        else if (overallRing?.Score is double ringOnly)
            convictionScore = ringOnly;

        ScoreDimension?[] all =
            [momentum, smartMoney, conviction, estimateEngine, growth, compoundingQuality, quality, valueCatalyst, overallRing];

        return new RingScoreResult
        {
            RingDimensions          = all.OfType<ScoreDimension>().ToList(),
            OverallRingScore        = overallRing,
            ForwardMomentumScore    = forwardMomentum,
            ConvictionScore         = convictionScore,
            ActiveForwardSignals    = activeSignals,
            ConvergencePremiumApplied = convergencePremium,
        };
    }

    // ── Pillar 1 — MOMENTUM ───────────────────────────────────────────────────────
    // "Is the price doing what strong stocks do?"
    // RsRating=0.30, SmaAlignment=0.30, Rsi=0.15, MultiFrameReturn=0.15,
    // ShortVolumeRatio=0.05, RelativeVolume=0.05

    private static ScoreDimension? ComputeMomentumPillar(StockAnalysisData data, StockAnalysisOptions options)
    {
        var fv = data.LatestFinviz;
        var (svr5, svr20) = StockScoringEngine.ComputeSvrAverages(data.ShortVolumeDaily);
        double? svrTrend = svr5.HasValue && svr20.HasValue ? svr5.Value - svr20.Value : null;

        double? rsScore         = data.RsRating.HasValue ? (data.RsRating.Value - 1.0) / 99.0 : null;
        double? smaScore        = ComputeFinvizSmaAlignment(fv);
        double? rsiScore        = fv?.Rsi14 is double rsi ? ScoringCurves.Rsi(rsi) : null;
        double? multiFrameScore = ComputeMultiFrameReturn(fv);
        double? shortVolScore   = svrTrend.HasValue ? ScoringCurves.ShortVolumeTrend(svrTrend.Value) : null;
        double? relVolScore     = fv?.RelativeVolume is double rv ? ScoringCurves.RelativeVolume(rv) : null;

        ScoreDimension[] leaves =
        [
            StockScoringEngine.Leaf("RsRating",         "12-month market-relative return percentile (1–100). Top-quintile stocks score ≥ 80.",                              0, rsScore,         0.30),
            StockScoringEngine.Leaf("SmaAlignment",     "Price vs SMA-20/50/200 (SMA-200 double-weight as primary trend anchor) + 52W high proximity. Proportional pts/max.", 1, smaScore,         0.30),
            StockScoringEngine.Leaf("Rsi",              "RSI(14): sweet zone 40–65. Overbought > 75 = penalty. < 30 = oversold recovery signal.",                            2, rsiScore,         0.15),
            StockScoringEngine.Leaf("MultiFrameReturn", "1M×50% + 3M×35% + 6M×15% blended return. Captures recent acceleration and sustained trend.",                       3, multiFrameScore,  0.15),
            StockScoringEngine.Leaf("ShortVolumeTrend", "FINRA SVR5-SVR20: negative = shorts covering (bullish); positive = piling in (bearish).",                           4, shortVolScore,    0.05),
            StockScoringEngine.Leaf("RelativeVolume",   "Relative volume vs 20d average. ≥ 1.5× on positive price = CAN SLIM breakout confirmation.",                        5, relVolScore,      0.05),
        ];

        var score = StockScoringEngine.WeightedDimensionScore(leaves);
        return score.HasValue
            ? new ScoreDimension("MomentumPillar", "Momentum",
                "Is the price doing what strong stocks do? RS Rating (30%), SMA alignment (30%), RSI(14) (15%), multi-frame return (15%), short volume trend (5%), relative volume (5%).",
                0, score, options.MomentumPillarRelativeWeight, leaves)
            : null;
    }

    // ── Pillar 2 — CONVICTION ─────────────────────────────────────────────────────
    // "Do the people with the most information agree?"
    // ConsensusLabel=0.20, AnalystRatio=0.30, InsiderActivity=0.15,
    // HedgeFundAccumulation=0.15, ShortInterest=0.10, InstitutionalOwnership=0.10

    private static ScoreDimension? ComputeConvictionPillar(StockAnalysisData data, StockAnalysisOptions options)
    {
        var tr = data.LatestTipRanks;
        var fv = data.LatestFinviz;

        double? consensusLabelScore = ScoringCurves.ConsensusLabel(tr?.AnalystConsensusLabel);
        double? analystRatioScore   = StockScoringEngine.AsymmetricBuyRatio(tr?.AnalystBuyCount, tr?.AnalystHoldCount, tr?.AnalystSellCount, options);
        double? hedgeFundScore      = StockScoringEngine.ComputeHedgeFundScore(data.HedgeFundTrend);

        // InsiderActivity dimension score (0–100) → leaf input expects 0–1
        var insiderDim   = StockScoringEngine.ComputeInsiderActivityDimension(tr, data.InsiderTransactions, data.LatestPrice, options);
        double? insiderScore = insiderDim?.Score is double s ? s / 100.0 : null;

        // Short interest: prefer Finviz ShortFloat (daily fill); fallback to TipRanks bi-weekly
        double? shortInterest      = fv?.ShortFloat ?? (tr?.ShortInterestPercent is decimal si ? (double)si : null);
        double? shortInterestScore = shortInterest.HasValue ? ScoringCurves.ShortInterestLevel(shortInterest.Value) : null;

        double? instOwnershipScore = fv?.InstitutionalOwnership is double io
            ? ScoringCurves.InstitutionalOwnership(io)
            : null;

        ScoreDimension[] leaves =
        [
            StockScoringEngine.Leaf("ConsensusLabel",        "TipRanks calibrated consensus label (Strong Buy … Strong Sell).",                             0, consensusLabelScore, 0.20),
            StockScoringEngine.Leaf("AnalystRatio",          "Asymmetric buy/hold/sell ratio with √(n/12) coverage discount. Sells penalised 2×.",          1, analystRatioScore,   0.30),
            StockScoringEngine.Leaf("InsiderActivity",       "Share-weighted insider net buyer ratio with recency flow, cluster depth and size signal.",    2, insiderScore,         0.15),
            StockScoringEngine.Leaf("HedgeFundAccumulation", "Recency-weighted quarterly 13F accumulation trend. Latest quarter dominates.",                 3, hedgeFundScore,       0.15),
            StockScoringEngine.Leaf("ShortInterest",         "Inverted short interest: Finviz ShortFloat (daily) preferred; TipRanks bi-weekly fallback.",   4, shortInterestScore,  0.10),
            StockScoringEngine.Leaf("InstitutionalOwnership","Finviz institutional ownership. O'Neil sweet spot 40–70 %; forced-selling risk above 85 %.", 5, instOwnershipScore,  0.10),
        ];

        var score = StockScoringEngine.WeightedDimensionScore(leaves);
        return score.HasValue
            ? new ScoreDimension("ConvictionPillar", "Conviction",
                "Do the people with the most information agree? Consensus label (20%), analyst ratio (30%), insider activity (15%), hedge fund accumulation (15%), short interest inverted (10%), institutional ownership (10%).",
                2, score, options.ConvictionPillarRelativeWeight, leaves)
            : null;
    }

    // ── Pillar 3 — GROWTH ─────────────────────────────────────────────────────────
    // "Is the business growing, and is that growth real and accelerating?"
    // EpsBeatStreak=0.20, RevenueBeatStreak=0.10, EpsGrowthAcceleration=0.20,
    // RevenueCagr5Y=0.20, EpsCagr5Y=0.15, EpsSurprise=0.15

    private static ScoreDimension? ComputeGrowthPillar(StockAnalysisData data, StockAnalysisOptions options)
    {
        var z  = data.LatestZacks;
        var em = data.EdgarMetrics;

        int? epsBeatStreak  = StockScoringEngine.ComputeEpsBeatStreak(data.EarningsHistory);
        int? revBeatStreak  = StockScoringEngine.ComputeRevenueBeatStreak(data.EarningsHistory);
        double? epsGrowthAccel = StockScoringEngine.ComputeEpsGrowthAcceleration(data.EarningsHistory);

        double? epsBeatScore     = epsBeatStreak.HasValue ? ScoringCurves.EpsBeatStreak(epsBeatStreak.Value) : null;
        double? revBeatScore     = revBeatStreak.HasValue ? ScoringCurves.EpsBeatStreak(revBeatStreak.Value) : null;
        double? epsGrowthScore   = epsGrowthAccel.HasValue ? ScoringCurves.GrowthAcceleration(epsGrowthAccel.Value) : null;
        double? revCagrScore     = em?.RevenueCagr5Y is double rc ? ScoringCurves.RevenueCagr(rc) : null;
        double? epsCagrScore     = em?.EpsCagr5Y is double ec ? ScoringCurves.EpsGrowth(ec) : null;
        double? epsSurpriseScore = z?.EpsLatestSurprise is decimal sur ? ScoringCurves.EpsSurprise((double)sur) : null;

        ScoreDimension[] leaves =
        [
            StockScoringEngine.Leaf("EpsBeatStreak",         "Consecutive EPS beats (0→0, 1→35, 2→60, 3→80, 4→95, 5+→100).",                                  0, epsBeatScore,     0.20),
            StockScoringEngine.Leaf("RevenueBeatStreak",     "Consecutive revenue beats (same curve as EPS beat streak).",                                     1, revBeatScore,     0.10),
            StockScoringEngine.Leaf("EpsGrowthAcceleration", "OLS slope of YoY EPS growth rates — O'Neil 'A' criterion. Accelerating = estimate reset cycle.", 2, epsGrowthScore,   0.20),
            StockScoringEngine.Leaf("RevenueCagr5Y",         "EDGAR filed 5-year revenue CAGR — authoritative, not analyst estimates.",                        3, revCagrScore,     0.20),
            StockScoringEngine.Leaf("EpsCagr5Y",             "EDGAR filed 5-year EPS CAGR — filed numbers, not forward estimates.",                            4, epsCagrScore,     0.15),
            StockScoringEngine.Leaf("EpsSurprise",           "Latest EPS actual vs consensus estimate.",                                                       5, epsSurpriseScore, 0.15),
        ];

        var score = StockScoringEngine.WeightedDimensionScore(leaves);
        return score.HasValue
            ? new ScoreDimension("GrowthPillar", "Growth",
                "Is the business growing and accelerating? EPS beat streak (20%), revenue beat streak (10%), EPS growth acceleration (20%), EDGAR revenue CAGR 5Y (20%), EDGAR EPS CAGR 5Y (15%), EPS surprise (15%).",
                4, score, options.GrowthPillarRelativeWeight, leaves)
            : null;
    }

    // ── Pillar 4 — QUALITY ────────────────────────────────────────────────────────
    // "Is the business financially healthy?"
    // GrossMargin=0.20, NetMargin=0.15, ReturnOnEquity=0.20,
    // FcfMargin=0.20, DebtTrend=0.15, CurrentRatio=0.10

    private static ScoreDimension? ComputeQualityPillar(StockAnalysisData data, StockAnalysisOptions options)
    {
        var em = data.EdgarMetrics;
        var fv = data.LatestFinviz;

        double? grossMarginScore  = em?.GrossMarginLatest is double gm ? ScoringCurves.GrossMargin(gm) : null;
        double? netMarginScore    = em?.NetMarginLatest is double nm ? ScoringCurves.NetMargin(nm) : null;
        // RoeTtm is a fraction (0.25 = 25 %); ReturnOnEquity curve expects percentage
        double? roeScore          = em?.RoeTtm is double roe ? ScoringCurves.ReturnOnEquity(roe * 100.0) : null;
        double? fcfMarginScore    = em?.FcfMarginLatest is double fcf ? ScoringCurves.FcfMargin(fcf) : null;
        double? debtTrendScore    = em?.DebtTrend is double dt ? ScoringCurves.DebtTrend(dt) : null;
        double? currentRatioScore = fv?.CurrentRatio is decimal cr ? ScoringCurves.CurrentRatio((double)cr) : null;

        ScoreDimension[] leaves =
        [
            StockScoringEngine.Leaf("GrossMargin",    "EDGAR filed gross margin (gross profit / revenue). Filed numbers, not estimates.",         0, grossMarginScore,  0.20),
            StockScoringEngine.Leaf("NetMargin",      "EDGAR filed net margin (net income / revenue).",                                          1, netMarginScore,    0.15),
            StockScoringEngine.Leaf("ReturnOnEquity", "EDGAR TTM return on equity. Peak 30–50 % for quality compounders.",                       2, roeScore,          0.20),
            StockScoringEngine.Leaf("FcfMargin",      "EDGAR FCF / revenue. Are earnings collectable in cash?",                                  3, fcfMarginScore,    0.20),
            StockScoringEngine.Leaf("DebtTrend",      "YoY change in net debt (EDGAR). Decreasing = healthier balance sheet.",                   4, debtTrendScore,    0.15),
            StockScoringEngine.Leaf("CurrentRatio",   "Finviz current ratio. Liquidity sweet spot 1.5–2.5×.",                                    5, currentRatioScore, 0.10),
        ];

        var score = StockScoringEngine.WeightedDimensionScore(leaves);
        return score.HasValue
            ? new ScoreDimension("QualityPillar", "Quality",
                "Is the business financially healthy? Gross margin (20%), net margin (15%), ROE (20%), FCF margin (20%), debt trend (15%), current ratio (10%). All EDGAR or Finviz.",
                6, score, options.QualityPillarRelativeWeight, leaves)
            : null;
    }

    // ── Bridge 1 — SMART MONEY (M ↔ C) ───────────────────────────────────────────
    // "Is price momentum supported by changing conviction?"
    // InvestorFlow=0.30, ConsensusDrift=0.30, OptionsSentiment=0.20, SmartScore=0.20

    private static ScoreDimension? ComputeSmartMoneyBridge(StockAnalysisData data, StockAnalysisOptions options)
    {
        var tr = data.LatestTipRanks;

        double? investor7d  = tr?.InvestorChange7Days is double c7  ? StockScoringEngine.NormaliseInvestorFlow(c7)  : null;
        double? investor30d = tr?.InvestorChange30Days is double c30 ? StockScoringEngine.NormaliseInvestorFlow(c30) : null;
        double? investorFlowScore = (investor7d, investor30d) switch
        {
            ({ } d7, { } d30) => d7 * 0.60 + d30 * 0.40,
            ({ } d7, null)    => d7  * (1.0 - Math.Pow(0.40, 1.5)),
            (null, { } d30)   => d30 * (1.0 - Math.Pow(0.60, 1.5)),
            _                 => null,
        };

        var consensusDrift = StockScoringEngine.ComputeConsensusDrift(data.ConsensusHistory);
        double? consensusDriftScore = consensusDrift.HasValue ? ScoringCurves.ConsensusDrift(consensusDrift.Value) : null;

        double? optionsSentimentScore = StockScoringEngine.ComputeOptionsSentimentScore(data.OptionsFlow);
        double? smartScore            = tr?.SmartScore is int ss ? (ss - 1) / 9.0 : null;

        ScoreDimension[] leaves =
        [
            StockScoringEngine.Leaf("InvestorFlow",    "Weighted investor portfolio allocation: 7d (60%) + 30d (40%).",                        0, investorFlowScore,     0.30),
            StockScoringEngine.Leaf("ConsensusDrift",  "90-day buy-ratio change. Improving consensus is more actionable than a static reading.",1, consensusDriftScore,   0.30),
            StockScoringEngine.Leaf("OptionsSentiment","Put/call flow asymmetry. Lower P/C = bullish call positioning.",                        2, optionsSentimentScore, 0.20),
            StockScoringEngine.Leaf("SmartScore",      "TipRanks SmartScore 1–10 composite. Anchors overall smart-money agreement.",            3, smartScore,            0.20),
        ];

        var score = StockScoringEngine.WeightedDimensionScore(leaves);
        return score.HasValue
            ? new ScoreDimension("SmartMoneyBridge", "Smart Money",
                "Is price momentum supported by changing conviction? Investor flow (30%), consensus drift (30%), options sentiment (20%), SmartScore (20%).",
                1, score, options.SmartMoneyBridgeRelativeWeight, leaves)
            : null;
    }

    // ── Bridge 2 — ESTIMATE ENGINE (C ↔ G) ───────────────────────────────────────
    // "Is analyst conviction backed by actual estimate revisions?"
    // ZacksRevision=0.25, PtRevisionVelocity=0.30, PtRevisionBurst=0.20, AnalystUpside=0.25

    private static ScoreDimension? ComputeEstimateEngineBridge(StockAnalysisData data, StockAnalysisOptions options)
    {
        var z  = data.LatestZacks;
        var tr = data.LatestTipRanks;
        var p  = data.LatestPrice;

        double? zacksRevisionScore = z?.ZacksRank is byte rank ? (5.0 - rank) / 4.0 : null;

        var ptRevisionComposite = StockScoringEngine.ComputePtRevisionScore(data.AnalystRatings, options);
        double? ptVelocityScore = ptRevisionComposite.HasValue ? ScoringCurves.PtRevisionVelocity(ptRevisionComposite.Value) : null;

        var ptBurstComposite = StockScoringEngine.ComputePtRevisionBurst(data.AnalystRatings, options);
        double? ptBurstScore = ptBurstComposite.HasValue ? ScoringCurves.PtRevisionVelocity(ptBurstComposite.Value) : null;

        var liveUpside = p?.Close > 0 && tr?.AnalystPriceTarget is decimal pt
            ? (double)((pt - p.Close) / p.Close)
            : (double?)null;
        double? analystUpsideScore = (liveUpside ?? tr?.AnalystUpsidePercent) is double up
            ? ScoringCurves.AnalystUpside(up) : null;

        ScoreDimension[] leaves =
        [
            StockScoringEngine.Leaf("ZacksRevision",      "Zacks Rank as estimate revision momentum: Rank 1 = strong upward revisions → 1.0.",           0, zacksRevisionScore, 0.25),
            StockScoringEngine.Leaf("PtRevisionVelocity", "Quality-weighted 90d PT revision direction. Positive = consensus raising targets.",             1, ptVelocityScore,    0.30),
            StockScoringEngine.Leaf("PtRevisionBurst",    "14-day post-earnings PT burst. Rapid consensus shifts after an EPS beat (≥ 2 revisions).",      2, ptBurstScore,       0.20),
            StockScoringEngine.Leaf("AnalystUpside",      "Live consensus PT upside: today's close vs consensus target price.",                            3, analystUpsideScore, 0.25),
        ];

        var score = StockScoringEngine.WeightedDimensionScore(leaves);
        return score.HasValue
            ? new ScoreDimension("EstimateEngineBridge", "Estimate Engine",
                "Is analyst conviction backed by actual estimate revisions? Zacks revision (25%), PT velocity 90d (30%), PT burst 14d (20%), analyst upside (25%).",
                3, score, options.EstimateEngineBridgeRelativeWeight, leaves)
            : null;
    }

    // ── Bridge 3 — COMPOUNDING QUALITY (G ↔ Q) ───────────────────────────────────
    // "Is the growth worth paying for and financially sustainable?"
    // PegRatio=0.35, EarningsQuality=0.30, FcfTrend=0.25, RdIntensity=0.10

    private static ScoreDimension? ComputeCompoundingQualityBridge(StockAnalysisData data, StockAnalysisOptions options)
    {
        var tr = data.LatestTipRanks;
        var em = data.EdgarMetrics;

        double? pegScore          = tr?.PegRatio is double peg ? ScoringCurves.PegRatio(peg) : null;
        double? earningsQualScore = em?.OcfNiRatio is double ocf ? ScoringCurves.EarningsQuality(ocf) : null;
        double? fcfTrendScore     = em?.FcfMarginSlope8Q is double slope ? ScoringCurves.FcfTrend(slope) : null;
        double? rdIntensityScore  = em?.RdToRevenue is double rd ? ScoringCurves.RdIntensity(rd) : null;

        ScoreDimension[] leaves =
        [
            StockScoringEngine.Leaf("PegRatio",       "P/E ÷ EPS growth (Peter Lynch). Sweet spot PEG = 1.0. PEG < 0.5 is rare and exceptional.",                       0, pegScore,          0.35),
            StockScoringEngine.Leaf("EarningsQuality","EDGAR OCF / Net Income (Sloan accruals anomaly). > 1.1 = cash-backed; < 0.7 = accruals risk.",                   1, earningsQualScore, 0.30),
            StockScoringEngine.Leaf("FcfTrend",       "OLS slope of FCF margin over 8 quarters. Positive slope = compounding cash generation.",                          2, fcfTrendScore,     0.25),
            StockScoringEngine.Leaf("RdIntensity",    "EDGAR R&D / Revenue. Positive for tech/pharma moat. Peak at 15–20%. Neutral (0.20) when absent.",                 3, rdIntensityScore,  0.10),
        ];

        var score = StockScoringEngine.WeightedDimensionScore(leaves);
        return score.HasValue
            ? new ScoreDimension("CompoundingQualityBridge", "Compounding Quality",
                "Is the growth worth paying for? PEG ratio (35%), earnings quality OCF/NI (30%), FCF trend (25%), R&D intensity (10%).",
                5, score, options.CompoundingQualityBridgeRelativeWeight, leaves)
            : null;
    }

    // ── Bridge 4 — VALUE CATALYST (Q ↔ M) ────────────────────────────────────────
    // "Is improving quality starting to move the price?"
    // PeRatio=0.30, 52WHighProximity=0.25, FundamentalScore=0.25, PiotroskiSignal=0.20

    private static ScoreDimension? ComputeValueCatalystBridge(StockAnalysisData data, StockAnalysisOptions options)
    {
        var tr = data.LatestTipRanks;
        var z  = data.LatestZacks;
        var p  = data.LatestPrice;
        var fv = data.LatestFinviz;
        var em = data.EdgarMetrics;

        var livePe = p?.Close > 0 && tr?.EpsTtm is double epsTtm && epsTtm > 0
            ? (double?)(double)p.Close / epsTtm : null;
        var pe = livePe ?? tr?.Pe ?? (z?.ForwardPeRatio is decimal fpe ? (double?)fpe : null);
        double? peScore = pe.HasValue ? ScoringCurves.PeRatio(pe.Value) : null;

        double? highProxScore  = fv?.FiftyTwoWeekHighDistance is double dist
            ? ScoringCurves.FiftyTwoWeekHighProximity(dist) : null;
        double? fundScoreLeaf  = tr?.FundamentalScore is double fs ? fs / 100.0 : null;
        double? piotroskiScore = em?.PiotroskiScore is int pScore ? ScoringCurves.Piotroski(pScore) : null;

        ScoreDimension[] leaves =
        [
            StockScoringEngine.Leaf("PeRatio",          "Live P/E ratio: at the junction of quality and momentum. Peak zone 12–20.",                       0, peScore,        0.30),
            StockScoringEngine.Leaf("52WHighProximity", "Finviz 52W high distance. Within 5% of high = breakout territory (O'Neil CAN SLIM).",              1, highProxScore,  0.25),
            StockScoringEngine.Leaf("FundamentalScore", "TipRanks proprietary fundamental score 0–100.",                                                    2, fundScoreLeaf,  0.25),
            StockScoringEngine.Leaf("PiotroskiSignal",  "EDGAR Piotroski F-Score 0–9 (Piotroski 2000). Improving balance sheet = value catalyst.",          3, piotroskiScore, 0.20),
        ];

        var score = StockScoringEngine.WeightedDimensionScore(leaves);
        return score.HasValue
            ? new ScoreDimension("ValueCatalystBridge", "Value Catalyst",
                "Is improving quality starting to move the price? P/E ratio (30%), 52W high proximity (25%), fundamental score (25%), Piotroski F-Score (20%).",
                7, score, options.ValueCatalystBridgeRelativeWeight, leaves)
            : null;
    }

    // ── Overall Ring Score ────────────────────────────────────────────────────────

    private static ScoreDimension? ComputeOverallRingScore(
        ScoreDimension? momentum, ScoreDimension? smartMoney,
        ScoreDimension? conviction, ScoreDimension? estimateEngine,
        ScoreDimension? growth, ScoreDimension? compoundingQuality,
        ScoreDimension? quality, ScoreDimension? valueCatalyst,
        StockAnalysisOptions options)
    {
        ScoreDimension[] contributors =
        [
            new("MomentumPillar",          "Momentum",            "", 0, momentum?.Score,           options.MomentumPillarRelativeWeight,          []),
            new("SmartMoneyBridge",        "Smart Money",         "", 1, smartMoney?.Score,          options.SmartMoneyBridgeRelativeWeight,         []),
            new("ConvictionPillar",        "Conviction",          "", 2, conviction?.Score,          options.ConvictionPillarRelativeWeight,         []),
            new("EstimateEngineBridge",    "Estimate Engine",     "", 3, estimateEngine?.Score,      options.EstimateEngineBridgeRelativeWeight,     []),
            new("GrowthPillar",            "Growth",              "", 4, growth?.Score,              options.GrowthPillarRelativeWeight,             []),
            new("CompoundingQualityBridge","Compounding Quality", "", 5, compoundingQuality?.Score,  options.CompoundingQualityBridgeRelativeWeight, []),
            new("QualityPillar",           "Quality",             "", 6, quality?.Score,             options.QualityPillarRelativeWeight,            []),
            new("ValueCatalystBridge",     "Value Catalyst",      "", 7, valueCatalyst?.Score,       options.ValueCatalystBridgeRelativeWeight,      []),
        ];

        var rawScore = StockScoringEngine.WeightedDimensionScore(contributors);
        return rawScore.HasValue
            ? new ScoreDimension("OverallRingScore", "Ring Score",
                "Factor Ring composite of 4 pillars (Momentum, Conviction, Growth, Quality; weight 2.0 each) and 4 bridges (Smart Money, Estimate Engine, Compounding Quality, Value Catalyst; weight 1.25 each). " +
                "Cross-sectional quality signal. ConvictionScore = ring × 0.40 + forward × 0.60.",
                0, rawScore, 0, [])
            : null;
    }

    // ── ForwardMomentumScore ──────────────────────────────────────────────────────
    // 7 change-signal leaves + convergence premium when ≥4 active and raw > 50.

    private static (ScoreDimension? Dimension, int ActiveSignals, bool ConvergencePremium) ComputeForwardMomentumScore(
        StockAnalysisData data, StockAnalysisOptions options)
    {
        var tr = data.LatestTipRanks;
        var fv = data.LatestFinviz;

        // 1. ZacksRankImprovement (0.20)
        double? zacksImprovScore = ComputeZacksRankImprovementScore(data);

        // 2. PtRevisionBurst14D (0.20)
        var ptBurst = StockScoringEngine.ComputePtRevisionBurst(data.AnalystRatings, options);
        double? ptBurstScore = ptBurst.HasValue ? ScoringCurves.PtRevisionVelocity(ptBurst.Value) : null;

        // 3. ConsensusDrift90D (0.15)
        var consensusDrift = StockScoringEngine.ComputeConsensusDrift(data.ConsensusHistory);
        double? consensusDriftScore = consensusDrift.HasValue ? ScoringCurves.ConsensusDrift(consensusDrift.Value) : null;

        // 4. TechnicalBreakout (0.15)
        double? technicalBreakoutScore = ComputeTechnicalBreakoutScore(fv);

        // 5. ScoreVelocity20D (0.15) — Phase 3: populated from StockScoreHistory OLS slope
        var velocitySlope = data.ScoreVelocity?.ScoreTrend;
        double? scoreVelocityScore = velocitySlope.HasValue
            ? ScoringCurves.ScoreVelocity20D(velocitySlope.Value)
            : null;

        // 6. InvestorFlowAcceleration (0.10)
        double? investorFlowAccelScore = ComputeInvestorFlowAccelScore(tr);

        // 7. SmartScoreChange (0.05)
        double? smartScoreChangeScore = ComputeSmartScoreChangeScore(tr, data.PreviousTipRanks);

        ScoreDimension[] leaves =
        [
            StockScoringEngine.Leaf("ZacksRankImprovement",    "Zacks Rank improved vs previous snapshot. Lower rank = better estimate revision momentum.",     0, zacksImprovScore,       0.20),
            StockScoringEngine.Leaf("PtRevisionBurst14D",      "14-day post-earnings PT burst. Rapid analyst consensus shift after an EPS beat.",               1, ptBurstScore,           0.20),
            StockScoringEngine.Leaf("ConsensusDrift90D",       "90-day buy-ratio change. Improving consensus is the earliest signal of developing conviction.", 2, consensusDriftScore,    0.15),
            StockScoringEngine.Leaf("TechnicalBreakout",       "Near 52W high (within 5%) + RelVol ≥ 1.5× (O'Neil CAN SLIM breakout confirmation).",           3, technicalBreakoutScore, 0.15),
            StockScoringEngine.Leaf("ScoreVelocity20D",        "20-day OverallRingScore OLS velocity (score pts/day). Populated from StockScoreHistory.",            4, scoreVelocityScore,     0.15),
            StockScoringEngine.Leaf("InvestorFlowAcceleration","7d flow more positive than 30d flow = portfolio rotation acceleration.",                        5, investorFlowAccelScore, 0.10),
            StockScoringEngine.Leaf("SmartScoreChange",        "TipRanks SmartScore delta between snapshots. Rising smart money agreement.",                    6, smartScoreChangeScore,  0.05),
        ];

        var rawScore = StockScoringEngine.WeightedDimensionScore(leaves);
        if (!rawScore.HasValue) return (null, 0, false);

        var activeSignals       = leaves.Count(l => l.Score.HasValue);
        var convergencePremium  = activeSignals >= 4 && rawScore.Value > 50;
        var finalScore          = convergencePremium
            ? Math.Min(100.0, Math.Round(rawScore.Value * 1.08, 1))
            : rawScore.Value;

        var dim = new ScoreDimension("ForwardMomentumScore", "Forward Momentum",
            "Which stocks are developing into winners over 2–12 weeks? 7 change-signal leaves. " +
            "Convergence premium ×1.08 when ≥4 signals are active and raw > 50 (Asness et al. 2013). " +
            "ScoreVelocity20D leaf active from Phase 3 (StockScoreHistory OLS slope).",
            0, finalScore, 0, leaves);

        return (dim, activeSignals, convergencePremium);
    }

    // ── Forward momentum leaf helpers ─────────────────────────────────────────────

    private static double? ComputeZacksRankImprovementScore(StockAnalysisData data)
    {
        if (data.LatestZacks?.ZacksRank is not byte newRank) return null;
        if (data.PreviousZacks?.ZacksRank is byte prevRank)
        {
            var delta = prevRank - newRank; // positive = rank improved (lower is better)
            return delta switch
            {
                >= 2 => 1.0,
                1    => 0.75,
                0    => 0.50,
                -1   => 0.25,
                _    => 0.05,
            };
        }
        // No previous snapshot — score current rank as directional proxy
        return (5.0 - newRank) / 4.0;
    }

    private static double? ComputeTechnicalBreakoutScore(FinvizSnapshot? fv)
    {
        if (fv is null) return null;
        var nearHigh   = fv.FiftyTwoWeekHighDistance is double d && d > -0.05;
        var highVolume = fv.RelativeVolume is double rv && rv >= 1.5;
        return (nearHigh, highVolume) switch
        {
            (true,  true)  => 1.0,
            (true,  false) => 0.70,
            (false, true)  => 0.45,
            _              => 0.20,
        };
    }

    private static double? ComputeInvestorFlowAccelScore(TipRanksRating? tr)
    {
        if (tr?.InvestorChange7Days is not double c7 || tr.InvestorChange30Days is not double c30)
            return null;
        return ScoringCurves.ConsensusDrift(c7 - c30);
    }

    private static double? ComputeSmartScoreChangeScore(TipRanksRating? current, TipRanksRating? previous)
    {
        if (current?.SmartScore is not int curr) return null;
        if (previous?.SmartScore is not int prev) return (curr - 1) / 9.0; // directional proxy
        var delta = curr - prev;
        return delta switch
        {
            >= 2 => 1.0,
            1    => 0.75,
            0    => 0.50,
            -1   => 0.25,
            _    => 0.05,
        };
    }

    // ── Momentum pillar helpers ───────────────────────────────────────────────────

    /// <summary>
    /// Finviz-based SMA alignment score.
    /// SMA-200 carries double weight (primary trend anchor); SMA-50 1.5×; SMA-20 1×.
    /// 52W high proximity adds one extra point when price is within 5% of the high.
    /// Score = covered_pts / possible_pts → [0, 1].
    /// </summary>
    private static double? ComputeFinvizSmaAlignment(FinvizSnapshot? fv)
    {
        if (fv is null) return null;
        var pts = 0.0;
        var max = 0.0;
        if (fv.Sma20Distance.HasValue)  { if (fv.Sma20Distance  > 0) pts += 1.0; max += 1.0; }
        if (fv.Sma50Distance.HasValue)  { if (fv.Sma50Distance  > 0) pts += 1.5; max += 1.5; }
        if (fv.Sma200Distance.HasValue) { if (fv.Sma200Distance > 0) pts += 2.0; max += 2.0; }
        if (fv.FiftyTwoWeekHighDistance.HasValue)
        {
            if (fv.FiftyTwoWeekHighDistance > -0.05) pts += 1.0;
            max += 1.0;
        }
        return max < double.Epsilon ? null : pts / max;
    }

    /// <summary>
    /// Blended multi-frame return: 1M×50% + 3M×35% + 6M×15%.
    /// Scored via <see cref="ScoringCurves.Momentum12M"/> which normalises return fractions.
    /// Returns null when no Finviz performance data is available.
    /// </summary>
    private static double? ComputeMultiFrameReturn(FinvizSnapshot? fv)
    {
        if (fv is null) return null;
        var items = new List<(double ret, double wt)>(3);
        if (fv.PerfMonth.HasValue)    items.Add((fv.PerfMonth.Value,    0.50));
        if (fv.PerfQuarter.HasValue)  items.Add((fv.PerfQuarter.Value,  0.35));
        if (fv.PerfHalfYear.HasValue) items.Add((fv.PerfHalfYear.Value, 0.15));
        if (items.Count == 0) return null;
        var totalWt = items.Sum(i => i.wt);
        var blended = items.Sum(i => i.ret * i.wt) / totalWt;
        return ScoringCurves.Momentum12M(blended);
    }
}
