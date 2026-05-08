using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Configuration;
using BullMonitor.Data.Analysis.Models;

namespace BullMonitor.Data.Analysis.Services;

/// <summary>
/// Factor Ring engine — 4 pillars + 4 bridges + ForwardMomentumScore.
/// <para>
/// Computes the Factor Ring scoring model,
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
        var momentum = ComputeMomentumPillar(data, options);
        var conviction = ComputeConvictionPillar(data, options);
        var growth = ComputeGrowthPillar(data, options);
        var quality = ComputeQualityPillar(data, options);
        var smartMoney = ComputeSmartMoneyBridge(data, options);
        var estimateEngine = ComputeEstimateEngineBridge(data, options);
        var compoundingQuality = ComputeCompoundingQualityBridge(data, options);
        var valueCatalyst = ComputeValueCatalystBridge(data, options);

        var overallRing = ComputeOverallRingScore(
            momentum, smartMoney, conviction, estimateEngine,
            growth, compoundingQuality, quality, valueCatalyst, options);

        var (forwardMomentum, activeSignals, convergencePremium) =
            ComputeForwardMomentumScore(data, options);

        // ── Foundation & Opportunity ─────────────────────────────────────────────
        var (foundationScore, opportunityScore, foundationSubNodes, opportunitySubNodes) =
            ComputeFoundationOpportunity(quality, compoundingQuality, growth,
                momentum, smartMoney, conviction, estimateEngine, valueCatalyst, forwardMomentum);

        double? convictionScore = null;
        if (foundationScore is double f && opportunityScore is double o)
            convictionScore = Math.Round(f * options.ConvictionRingWeight + o * options.ConvictionForwardWeight, 1);
        else if (foundationScore is double fOnly)
            convictionScore = fOnly;

        // ── Four-Pillar Architecture (Phase 1) ───────────────────────────────────
        // Runs in parallel with ring engine; produces Foundation/Trajectory/Timing/Environment scores
        // with ConvictionScore computed via multiplicative formula.
        var fourPillar = FourPillarEngine.Compute(
            data, quality, compoundingQuality, growth, valueCatalyst,
            momentum, smartMoney, conviction, estimateEngine, options);

        // ── Conviction Modifiers (episodic events) ───────────────────────────────────
        // Computed after fourPillar so modifiers can check pillar scores/velocities for refined signals
        var modifiers = ComputeConvictionModifiers(data, quality, estimateEngine, forwardMomentum, fourPillar);
        var modifierSum = modifiers.Sum(m => m.Points);
        double? adjustedConviction = convictionScore.HasValue
            ? Math.Clamp(Math.Round(convictionScore.Value + modifierSum, 1), 0, 100)
            : null;

        // ── Dimension lists for two-ring display ─────────────────────────────────
        ScoreDimension?[] allRing = [momentum, smartMoney, conviction, estimateEngine, growth, compoundingQuality, quality, valueCatalyst, overallRing];

        return new RingScoreResult
        {
            RingDimensions = allRing.OfType<ScoreDimension>().ToList(),
            FoundationDimensions = foundationSubNodes,
            OpportunityDimensions = opportunitySubNodes,
            OverallRingScore = overallRing,
            FoundationScore = foundationScore,
            OpportunityScore = opportunityScore,
            ForwardMomentumScore = forwardMomentum,
            ConvictionScore = convictionScore,
            AdjustedConvictionScore = adjustedConviction,
            ConvictionModifiers = modifiers,
            ActiveForwardSignals = activeSignals,
            ConvergencePremiumApplied = convergencePremium,
            FourPillar = fourPillar,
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

        double? rsScore = data.RsRating.HasValue ? (data.RsRating.Value - 1.0) / 99.0 : null;
        double? smaScore = ComputeFinvizSmaAlignment(fv);
        double? rsiScore = fv?.Rsi14 is double rsi ? ScoringCurves.Rsi(rsi) : null;
        double? multiFrameScore = ComputeMultiFrameReturn(fv);
        double? shortVolScore = svrTrend.HasValue ? ScoringCurves.ShortVolumeTrend(svrTrend.Value) : null;
        double? relVolScore = fv?.RelativeVolume is double rv ? ScoringCurves.RelativeVolume(rv) : null;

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
    // ConsensusLabel=0.15, AnalystRatio=0.22, BestAnalystRatio=0.15,
    // InsiderActivity=0.12, HedgeFundAccumulation=0.12, ShortInterest=0.08,
    // InstitutionalOwnership=0.08, NewsSentiment=0.08

    private static ScoreDimension? ComputeConvictionPillar(StockAnalysisData data, StockAnalysisOptions options)
    {
        var tr = data.LatestTipRanks;
        var fv = data.LatestFinviz;

        double? consensusLabelScore = ScoringCurves.ConsensusLabel(tr?.AnalystConsensusLabel);
        double? analystRatioScore = StockScoringEngine.AsymmetricBuyRatio(tr?.AnalystBuyCount, tr?.AnalystHoldCount, tr?.AnalystSellCount, options);
        double? bestAnalystRatioScore = StockScoringEngine.AsymmetricBuyRatio(tr?.BestAnalystBuyCount, tr?.BestAnalystHoldCount, tr?.BestAnalystSellCount, options);
        double? hedgeFundScore = StockScoringEngine.ComputeHedgeFundScore(data.HedgeFundTrend);
        double? newsSentimentScore = tr?.NewsSentimentScore is double ns ? ScoringCurves.NewsSentiment(ns) : null;

        var insiderDim = StockScoringEngine.ComputeInsiderActivityDimension(tr, data.InsiderTransactions, data.LatestPrice, options);
        double? insiderScore = insiderDim?.Score is double s ? s / 100.0 : null;

        double? shortInterest = fv?.ShortFloat
            ?? data.CoalesceFinviz(f => f.ShortFloat)
            ?? (tr?.ShortInterestPercent is decimal si ? (double)si : null);
        double? shortInterestScore = shortInterest.HasValue ? ScoringCurves.ShortInterestLevel(shortInterest.Value) : null;

        double? instOwnershipScore = (fv?.InstitutionalOwnership ?? data.CoalesceFinviz(f => f.InstitutionalOwnership)) is double io
            ? ScoringCurves.InstitutionalOwnership(io)
            : null;

        ScoreDimension[] leaves =
        [
            StockScoringEngine.Leaf("ConsensusLabel",        "TipRanks calibrated consensus label (Strong Buy … Strong Sell).",                                     0, consensusLabelScore,   0.15),
            StockScoringEngine.Leaf("AnalystRatio",          "Asymmetric buy/hold/sell ratio with √(n/12) coverage discount. Sells penalised 2×.",                  1, analystRatioScore,     0.22),
            StockScoringEngine.Leaf("BestAnalystRatio",      "Same ratio restricted to top-ranked analysts only. High-quality signal: fewer but more accurate.",    2, bestAnalystRatioScore, 0.15),
            StockScoringEngine.Leaf("InsiderActivity",       "Share-weighted insider net buyer ratio with recency flow, cluster depth and size signal.",            3, insiderScore,           0.12),
            StockScoringEngine.Leaf("HedgeFundAccumulation", "Recency-weighted quarterly 13F accumulation trend. Latest quarter dominates.",                         4, hedgeFundScore,         0.12),
            StockScoringEngine.Leaf("ShortInterest",         "Inverted short interest: Finviz ShortFloat (daily) preferred; TipRanks bi-weekly fallback.",           5, shortInterestScore,    0.08),
            StockScoringEngine.Leaf("InstitutionalOwnership","Finviz institutional ownership. O'Neil sweet spot 40–70 %; forced-selling risk above 85 %.",         6, instOwnershipScore,    0.08),
            StockScoringEngine.Leaf("NewsSentiment",         "TipRanks news sentiment score 0–1. Positive newsflow is an early-warning institutional signal.",      7, newsSentimentScore,    0.08),
        ];

        var score = StockScoringEngine.WeightedDimensionScore(leaves);
        return score.HasValue
            ? new ScoreDimension("ConvictionPillar", "Conviction",
                "Do the people with the most information agree? Consensus label (15%), analyst ratio (22%), best-analyst ratio (15%), insider activity (12%), hedge fund (12%), short interest (8%), institutional ownership (8%), news sentiment (8%).",
                2, score, options.ConvictionPillarRelativeWeight, leaves)
            : null;
    }

    // ── Pillar 3 — GROWTH ─────────────────────────────────────────────────────────
    // "Is the business growing, and is that growth real and accelerating?"
    // EpsBeatStreak=0.20, RevenueBeatStreak=0.10, EpsGrowthAcceleration=0.20,
    // RevenueCagr5Y=0.20, EpsCagr5Y=0.15, EpsSurprise=0.15

    private static ScoreDimension? ComputeGrowthPillar(StockAnalysisData data, StockAnalysisOptions options)
    {
        var z = data.LatestZacks;
        var em = data.EdgarMetrics;

        int? epsBeatStreak = StockScoringEngine.ComputeEpsBeatStreak(data.EarningsHistory);
        int? revBeatStreak = StockScoringEngine.ComputeRevenueBeatStreak(data.EarningsHistory);
        double? epsGrowthAccel = StockScoringEngine.ComputeEpsGrowthAcceleration(data.EarningsHistory);

        double? epsBeatScore = epsBeatStreak.HasValue ? ScoringCurves.EpsBeatStreak(epsBeatStreak.Value) : null;
        double? revBeatScore = revBeatStreak.HasValue ? ScoringCurves.EpsBeatStreak(revBeatStreak.Value) : null;
        double? epsGrowthScore = epsGrowthAccel.HasValue ? ScoringCurves.GrowthAcceleration(epsGrowthAccel.Value) : null;
        bool usingRevCagr3Y = em?.RevenueCagr5Y is null && em?.RevenueCagr3Y is not null;
        bool usingEpsCagr3Y = em?.EpsCagr5Y is null && em?.EpsCagr3Y is not null;

        double? revCagrScore = em is not null && (em.RevenueCagr5Y ?? em.RevenueCagr3Y) is double revCagrValue
            ? ScoringCurves.RevenueCagr(revCagrValue) * (usingRevCagr3Y ? options.ShortCagrHistoryDiscount : 1.0)
            : null;
        double? epsCagrScore = em is not null && (em.EpsCagr5Y ?? em.EpsCagr3Y) is double epsCagrValue
            ? ScoringCurves.EpsGrowth(epsCagrValue) * (usingEpsCagr3Y ? options.ShortCagrHistoryDiscount : 1.0)
            : null;

        var revCagrLabel = usingRevCagr3Y ? "RevenueCagr3Y" : "RevenueCagr5Y";
        var epsCagrLabel = usingEpsCagr3Y ? "EpsCagr3Y" : "EpsCagr5Y";
        double? epsSurpriseScore = z?.EpsLatestSurprise is decimal sur ? ScoringCurves.EpsSurprise((double)sur) : null;

        ScoreDimension[] leaves =
        [
            StockScoringEngine.Leaf("EpsBeatStreak",         "Consecutive EPS beats (0→0, 1→35, 2→60, 3→80, 4→95, 5+→100).",                                  0, epsBeatScore,     0.20),
            StockScoringEngine.Leaf("RevenueBeatStreak",     "Consecutive revenue beats (same curve as EPS beat streak).",                                     1, revBeatScore,     0.10),
            StockScoringEngine.Leaf("EpsGrowthAcceleration", "OLS slope of YoY EPS growth rates — O'Neil 'A' criterion. Accelerating = estimate reset cycle.", 2, epsGrowthScore,   0.20),
            StockScoringEngine.Leaf(revCagrLabel,            "EDGAR filed revenue CAGR (5Y preferred, 3Y fallback with discount for young companies).",                      3, revCagrScore,     0.20),
            StockScoringEngine.Leaf(epsCagrLabel,            "EDGAR filed EPS CAGR (5Y preferred, 3Y fallback with discount for young companies).",                          4, epsCagrScore,     0.15),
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
    // GrossMargin=0.17, NetMargin=0.14, ReturnOnEquity=0.17, FcfMargin=0.17,
    // DebtTrend=0.13, CurrentRatio=0.10, GrossMarginTrend=0.07, InterestCoverage=0.05

    private static ScoreDimension? ComputeQualityPillar(StockAnalysisData data, StockAnalysisOptions options)
    {
        var em = data.EdgarMetrics;

        double? grossMarginScore = em?.GrossMarginLatest is double gm ? ScoringCurves.GrossMargin(gm) : null;
        double? netMarginScore = em?.NetMarginLatest is double nm ? ScoringCurves.NetMargin(nm) : null;
        double? roeScore = em?.RoeTtm is double roe ? ScoringCurves.ReturnOnEquity(roe * 100.0) : null;
        double? fcfMarginScore = em?.FcfMarginLatest is double fcf ? ScoringCurves.FcfMargin(fcf) : null;
        double? debtTrendScore = em?.DebtTrend is double dt ? ScoringCurves.DebtTrend(dt) : null;
        double? currentRatioScore = data.CoalesceFinviz(f => f.CurrentRatio) is decimal cr ? ScoringCurves.CurrentRatio((double)cr) : null;
        double? grossMarginTrendScore = em?.GrossMarginTrend is double gmt ? ScoringCurves.GrossMarginTrend(gmt) : null;
        double? interestCoverageScore = em?.InterestCoverage is double ic ? ScoringCurves.InterestCoverage(ic) : null;
        double? sgaLeverageScore = em?.SgaToRevenueTrend is double sga ? ScoringCurves.SgaLeverage(sga) : null;
        double? netMarginTrendScore = em?.NetMarginSlope8Q is double nmt ? ScoringCurves.NetMarginTrend(nmt) : null;

        ScoreDimension[] leaves =
        [
            StockScoringEngine.Leaf("GrossMargin",      "EDGAR filed gross margin (gross profit / revenue). Filed numbers, not estimates.",               0, grossMarginScore,      0.14),
            StockScoringEngine.Leaf("NetMargin",        "EDGAR filed net margin (net income / revenue).",                                                1, netMarginScore,        0.11),
            StockScoringEngine.Leaf("ReturnOnEquity",   "EDGAR TTM return on equity. Peak 30–50 % for quality compounders.",                             2, roeScore,              0.14),
            StockScoringEngine.Leaf("FcfMargin",        "EDGAR FCF / revenue. Are earnings collectable in cash?",                                        3, fcfMarginScore,        0.14),
            StockScoringEngine.Leaf("DebtTrend",        "YoY change in net debt (EDGAR). Decreasing = healthier balance sheet.",                         4, debtTrendScore,        0.10),
            StockScoringEngine.Leaf("CurrentRatio",     "Finviz current ratio. Liquidity sweet spot 1.5–2.5×.",                                          5, currentRatioScore,     0.08),
            StockScoringEngine.Leaf("GrossMarginTrend", "EDGAR 5Y annual gross margin OLS slope. Widening = moat strengthening (Novy-Marx 2013).",      6, grossMarginTrendScore, 0.06),
            StockScoringEngine.Leaf("InterestCoverage", "EDGAR EBIT / interest expense. < 1.5× = distress risk; > 8× = fortress balance sheet.",        7, interestCoverageScore, 0.05),
            StockScoringEngine.Leaf("SgaLeverage",      "EDGAR SGA/Revenue 5Y slope. Negative = operating leverage (scale economies).",                  8, sgaLeverageScore,      0.08),
            StockScoringEngine.Leaf("NetMarginTrend",   "EDGAR quarterly net margin 8Q slope. Catches margin expansion/compression between annual filings.", 9, netMarginTrendScore, 0.10),
        ];

        var score = StockScoringEngine.WeightedDimensionScore(leaves);
        return score.HasValue
            ? new ScoreDimension("QualityPillar", "Quality",
                "Is the business financially healthy? Gross margin (14%), ROE (14%), FCF margin (14%), net margin (11%), debt trend (10%), net margin trend Q (10%), SGA leverage (8%), current ratio (8%), gross margin trend (6%), interest coverage (5%).",
                6, score, options.QualityPillarRelativeWeight, leaves)
            : null;
    }

    // ── Bridge 1 — SMART MONEY (M ↔ C) ───────────────────────────────────────────
    // "Is price momentum supported by changing conviction?"
    // InvestorFlow=0.30, ConsensusDrift=0.30, OptionsSentiment=0.20, SmartScore=0.20

    private static ScoreDimension? ComputeSmartMoneyBridge(StockAnalysisData data, StockAnalysisOptions options)
    {
        var tr = data.LatestTipRanks;

        double? investor7d = tr?.InvestorChange7Days is double c7 ? StockScoringEngine.NormaliseInvestorFlow(c7) : null;
        double? investor30d = tr?.InvestorChange30Days is double c30 ? StockScoringEngine.NormaliseInvestorFlow(c30) : null;
        double? investorFlowScore = (investor7d, investor30d) switch
        {
            ({ } d7, { } d30) => d7 * 0.60 + d30 * 0.40,
            ({ } d7, null) => d7 * (1.0 - Math.Pow(0.40, 1.5)),
            (null, { } d30) => d30 * (1.0 - Math.Pow(0.60, 1.5)),
            _ => null,
        };

        var consensusDrift = StockScoringEngine.ComputeConsensusDrift(data.ConsensusHistory);
        double? consensusDriftScore = consensusDrift.HasValue ? ScoringCurves.ConsensusDrift(consensusDrift.Value) : null;

        double? optionsSentimentScore = StockScoringEngine.ComputeOptionsSentimentScore(data.OptionsFlow);
        double? smartScore = tr?.SmartScore is int ss
            ? ScoringCurves.SmartScoreWithMomentum(ss, data.PreviousTipRanks?.SmartScore)
            : null;

        ScoreDimension[] leaves =
        [
            StockScoringEngine.Leaf("InvestorFlow",    "Weighted investor portfolio allocation: 7d (60%) + 30d (40%).",                        0, investorFlowScore,     0.30),
            StockScoringEngine.Leaf("ConsensusDrift",  "90-day buy-ratio change. Improving consensus is more actionable than a static reading.",1, consensusDriftScore,   0.30),
            StockScoringEngine.Leaf("OptionsSentiment","Put/call flow asymmetry. Lower P/C = bullish call positioning.",                        2, optionsSentimentScore, 0.20),
            StockScoringEngine.Leaf("SmartScore",      "TipRanks SmartScore 1–10 level + change. Rising to 10 scores higher than a stale 10; downgrade from top tier is heavily penalised.", 3, smartScore, 0.20),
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
    // ZacksRankLevel=0.20, PtRevisionVelocity=0.25, PtRevisionBurst=0.20,
    // AnalystUpside=0.20, EpsEstimateRevisionTrend=0.15

    private static ScoreDimension? ComputeEstimateEngineBridge(StockAnalysisData data, StockAnalysisOptions options)
    {
        var z = data.LatestZacks;
        var tr = data.LatestTipRanks;
        var p = data.LatestPrice;

        // ZacksRankLevel: absolute rank level (1=best, 5=worst) → [0, 1]
        double? zacksRankLevelScore = z?.ZacksRank is byte rank ? ScoringCurves.ZacksRankLevel(rank) : null;

        var ptRevisionComposite = StockScoringEngine.ComputePtRevisionScore(data.AnalystRatings, options);
        double? ptVelocityScore = ptRevisionComposite.HasValue ? ScoringCurves.PtRevisionVelocity(ptRevisionComposite.Value) : null;

        var ptBurstComposite = StockScoringEngine.ComputePtRevisionBurst(data.AnalystRatings, options);
        double? ptBurstScore = ptBurstComposite.HasValue ? ScoringCurves.PtRevisionVelocity(ptBurstComposite.Value) : null;

        var liveUpside = p?.Close > 0 && tr?.AnalystPriceTarget is decimal pt
            ? (double)((pt - p.Close) / p.Close)
            : (double?)null;
        double? analystUpsideScore = (liveUpside ?? tr?.AnalystUpsidePercent) is double up
            ? ScoringCurves.AnalystUpside(up) : null;

        // EpsEstimateRevisionTrend: % change in current-year EPS estimate between two Zacks snapshots
        double? epsRevisionScore = null;
        if (data.PreviousZacks?.EpsCurrentYearEstimate is decimal prevEps && prevEps != 0
            && z?.EpsCurrentYearEstimate is decimal curEps)
        {
            var pctChange = (double)((curEps - prevEps) / Math.Abs(prevEps));
            epsRevisionScore = ScoringCurves.EpsEstimateRevision(pctChange);
        }

        ScoreDimension[] leaves =
        [
            StockScoringEngine.Leaf("ZacksRankLevel",          "Zacks Rank absolute level: Rank 1 (Strong Buy) = 1.0, Rank 5 (Strong Sell) = 0.0.",              0, zacksRankLevelScore, 0.20),
            StockScoringEngine.Leaf("PtRevisionVelocity",      "Quality-weighted 90d PT revision direction. Positive = consensus raising targets.",               1, ptVelocityScore,     0.25),
            StockScoringEngine.Leaf("PtRevisionBurst",         "14-day post-earnings PT burst. Rapid consensus shifts after an EPS beat (≥ 2 revisions).",        2, ptBurstScore,        0.20),
            StockScoringEngine.Leaf("AnalystUpside",           "Live consensus PT upside: today's close vs consensus target price.",                              3, analystUpsideScore,  0.20),
            StockScoringEngine.Leaf("EpsEstimateRevisionTrend","% change in current-year EPS consensus between Zacks snapshots. Positive = street upgrading.",   4, epsRevisionScore,    0.15),
        ];

        var score = StockScoringEngine.WeightedDimensionScore(leaves);
        return score.HasValue
            ? new ScoreDimension("EstimateEngineBridge", "Estimate Engine",
                "Is analyst conviction backed by actual estimate revisions? Zacks rank level (20%), PT velocity 90d (25%), PT burst 14d (20%), analyst upside (20%), EPS estimate revision trend (15%).",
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

        double? pegScore = (data.CoalescedPegRatio ?? tr?.PegRatio) is double peg ? ScoringCurves.PegRatio(peg) : null;
        double? earningsQualScore = em?.OcfNiRatio is double ocf ? ScoringCurves.EarningsQuality(ocf) : null;
        double? fcfTrendScore = em?.FcfMarginSlope8Q is double slope ? ScoringCurves.FcfTrend(slope) : null;
        double? rdIntensityScore = em?.RdToRevenue is double rd ? ScoringCurves.RdIntensity(rd) : null;
        double? sbcFcfScore = em?.SbcAdjustedFcfMargin is double sbcFcf ? ScoringCurves.SbcAdjustedFcfMargin(sbcFcf) : null;
        double? dilutionScore = em?.DilutionRate is double dr ? ScoringCurves.DilutionRate(dr) : null;
        double? revAccelScore = em?.RevenueGrowthAcceleration6Q is double ra ? ScoringCurves.RevenueAcceleration(ra) : null;
        double? roeTrendScore = em?.QuarterlyRoeTrend6Q is double rt ? ScoringCurves.RoeTrend(rt) : null;

        ScoreDimension[] leaves =
        [
            StockScoringEngine.Leaf("PegRatio",            "P/E ÷ EPS growth (Peter Lynch). Sweet spot PEG = 1.0. PEG < 0.5 is rare and exceptional.",                       0, pegScore,          0.22),
            StockScoringEngine.Leaf("EarningsQuality",     "EDGAR OCF / Net Income (Sloan accruals anomaly). > 1.1 = cash-backed; < 0.7 = accruals risk.",                   1, earningsQualScore, 0.18),
            StockScoringEngine.Leaf("FcfTrend",            "OLS slope of FCF margin over 8 quarters. Positive slope = compounding cash generation.",                          2, fcfTrendScore,     0.14),
            StockScoringEngine.Leaf("SbcAdjustedFcfMargin","EDGAR (OCF−CapEx−SBC)/Revenue. Honest FCF for tech — penalises dilution-funded growth.",                          3, sbcFcfScore,       0.10),
            StockScoringEngine.Leaf("DilutionRate",        "EDGAR YoY diluted share count change. Negative = buybacks (shareholder-friendly); > 3% = red flag.",              4, dilutionScore,     0.10),
            StockScoringEngine.Leaf("RevenueAcceleration", "EDGAR quarterly YoY revenue growth slope (6Q). Positive = growth accelerating (O'Neil 'C' criterion).",           5, revAccelScore,     0.12),
            StockScoringEngine.Leaf("RoeTrend",            "EDGAR quarterly ROE slope (6Q). Positive = capital efficiency improving; catches cyclical turns.",                 6, roeTrendScore,     0.08),
            StockScoringEngine.Leaf("RdIntensity",         "EDGAR R&D / Revenue. Positive for tech/pharma moat. Peak at 15–20%. Neutral (0.20) when absent.",                 7, rdIntensityScore,  0.06),
        ];

        var score = StockScoringEngine.WeightedDimensionScore(leaves);
        return score.HasValue
            ? new ScoreDimension("CompoundingQualityBridge", "Compounding Quality",
                "Is the growth worth paying for? PEG (22%), earnings quality (18%), FCF trend (14%), revenue acceleration Q (12%), SBC-adj FCF (10%), dilution (10%), ROE trend Q (8%), R&D intensity (6%).",
                5, score, options.CompoundingQualityBridgeRelativeWeight, leaves)
            : null;
    }

    // ── Bridge 4 — VALUE CATALYST (Q ↔ M) ────────────────────────────────────────
    // "Is improving quality starting to move the price?"
    // PeRatio=0.30, 52WHighProximity=0.25, FundamentalScore=0.25, PiotroskiSignal=0.20

    private static ScoreDimension? ComputeValueCatalystBridge(StockAnalysisData data, StockAnalysisOptions options)
    {
        var tr = data.LatestTipRanks;
        var z = data.LatestZacks;
        var p = data.LatestPrice;
        var fv = data.LatestFinviz;
        var em = data.EdgarMetrics;

        var livePe = p?.Close > 0 && tr?.EpsTtm is double epsTtm && epsTtm > 0
            ? (double?)(double)p.Close / epsTtm : null;
        var pe = livePe ?? data.CoalescedPe ?? tr?.Pe ?? (z?.ForwardPeRatio is decimal fpe ? (double?)fpe : null);
        double? peScore = pe.HasValue ? ScoringCurves.PeRatio(pe.Value) : null;

        double? highProxScore = fv?.FiftyTwoWeekHighDistance is double dist
            ? ScoringCurves.FiftyTwoWeekHighProximity(dist) : null;
        double? fundScoreLeaf = (data.CoalescedFundamentalScore ?? tr?.FundamentalScore) is double fs ? fs / 100.0 : null;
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
    // 10 change-signal leaves + convergence premium when ≥4 active and raw > 50.

    private static (ScoreDimension? Dimension, int ActiveSignals, bool ConvergencePremium) ComputeForwardMomentumScore(
        StockAnalysisData data, StockAnalysisOptions options)
    {
        var tr = data.LatestTipRanks;
        var fv = data.LatestFinviz;

        // 1. ZacksRankImprovement (0.17)
        double? zacksImprovScore = ComputeZacksRankImprovementScore(data);

        // 2. PtRevisionBurst14D (0.17)
        var ptBurst = StockScoringEngine.ComputePtRevisionBurst(data.AnalystRatings, options);
        double? ptBurstScore = ptBurst.HasValue ? ScoringCurves.PtRevisionVelocity(ptBurst.Value) : null;

        // 3. ConsensusDrift90D (0.13)
        var consensusDrift = StockScoringEngine.ComputeConsensusDrift(data.ConsensusHistory);
        double? consensusDriftScore = consensusDrift.HasValue ? ScoringCurves.ConsensusDrift(consensusDrift.Value) : null;

        // 4. TechnicalBreakout (0.13)
        double? technicalBreakoutScore = ComputeTechnicalBreakoutScore(fv);

        // 5. ScoreVelocity20D (0.13) — Phase 3: populated from StockScoreHistory OLS slope
        var velocitySlope = data.ScoreVelocity?.ScoreTrend;
        double? scoreVelocityScore = velocitySlope.HasValue
            ? ScoringCurves.ScoreVelocity20D(velocitySlope.Value)
            : null;

        // 6. InvestorFlowAcceleration (0.08)
        double? investorFlowAccelScore = ComputeInvestorFlowAccelScore(tr);

        // 7. SmartScoreChange (0.04)
        double? smartScoreChangeScore = ComputeSmartScoreChangeScore(tr, data.PreviousTipRanks);

        // 8. NewsSentiment (0.10)
        double? newsSentimentScore = tr?.NewsSentimentScore is double ns ? ScoringCurves.NewsSentiment(ns) : null;

        // 9. BloggerSentiment (0.06)
        double? bloggerSentimentScore = tr?.BloggerRatioPositive is double bp ? ScoringCurves.BloggerSentiment(bp) : null;

        // 10. SmartScoreLevel (0.04) — absolute level as a floor signal
        double? smartScoreLevelScore = tr?.SmartScore is int ss ? ScoringCurves.SmartScoreLevel(ss) : null;

        ScoreDimension[] leaves =
        [
            StockScoringEngine.Leaf("ZacksRankImprovement",    "Zacks Rank improved vs previous snapshot. Lower rank = better estimate revision momentum.",      0, zacksImprovScore,       0.17),
            StockScoringEngine.Leaf("PtRevisionBurst14D",      "14-day post-earnings PT burst. Rapid analyst consensus shift after an EPS beat.",                1, ptBurstScore,           0.17),
            StockScoringEngine.Leaf("ConsensusDrift90D",       "90-day buy-ratio change. Improving consensus is the earliest signal of developing conviction.",  2, consensusDriftScore,    0.13),
            StockScoringEngine.Leaf("TechnicalBreakout",       "Near 52W high (within 5%) + RelVol ≥ 1.5× (O'Neil CAN SLIM breakout confirmation).",            3, technicalBreakoutScore, 0.13),
            StockScoringEngine.Leaf("ScoreVelocity20D",        "20-day OverallRingScore OLS velocity (score pts/day). Populated from StockScoreHistory.",        4, scoreVelocityScore,     0.13),
            StockScoringEngine.Leaf("InvestorFlowAcceleration","7d flow more positive than 30d flow = portfolio rotation acceleration.",                         5, investorFlowAccelScore, 0.08),
            StockScoringEngine.Leaf("SmartScoreChange",        "TipRanks SmartScore delta between snapshots. Rising smart money agreement.",                     6, smartScoreChangeScore,  0.04),
            StockScoringEngine.Leaf("NewsSentiment",           "TipRanks news sentiment 0–1. Positive newsflow is an early institutional accumulation signal.",  7, newsSentimentScore,     0.10),
            StockScoringEngine.Leaf("BloggerSentiment",        "Retail blogger positive ratio (weak but contrarian-aware signal).",                              8, bloggerSentimentScore,  0.06),
            StockScoringEngine.Leaf("SmartScoreLevel",         "TipRanks SmartScore absolute level 1–10. Floor signal anchoring overall smart-money quality.",   9, smartScoreLevelScore,   0.04),
        ];

        var rawScore = StockScoringEngine.WeightedDimensionScore(leaves);
        if (!rawScore.HasValue) return (null, 0, false);

        var activeSignals = leaves.Count(l => l.Score.HasValue);
        var convergencePremium = activeSignals >= 4 && rawScore.Value > 50;
        var finalScore = convergencePremium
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
                1 => 0.75,
                0 => 0.50,
                -1 => 0.25,
                _ => 0.05,
            };
        }
        // No previous snapshot — score current rank as directional proxy
        return (5.0 - newRank) / 4.0;
    }

    private static double? ComputeTechnicalBreakoutScore(FinvizSnapshot? fv)
    {
        if (fv is null) return null;
        var nearHigh = fv.FiftyTwoWeekHighDistance is double d && d > -0.05;
        var highVolume = fv.RelativeVolume is double rv && rv >= 1.5;
        return (nearHigh, highVolume) switch
        {
            (true, true) => 1.0,
            (true, false) => 0.70,
            (false, true) => 0.45,
            _ => 0.20,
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
            1 => 0.75,
            0 => 0.50,
            -1 => 0.25,
            _ => 0.05,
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
        if (fv.Sma20Distance.HasValue) { if (fv.Sma20Distance > 0) pts += 1.0; max += 1.0; }
        if (fv.Sma50Distance.HasValue) { if (fv.Sma50Distance > 0) pts += 1.5; max += 1.5; }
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
        if (fv.PerfMonth.HasValue) items.Add((fv.PerfMonth.Value, 0.50));
        if (fv.PerfQuarter.HasValue) items.Add((fv.PerfQuarter.Value, 0.35));
        if (fv.PerfHalfYear.HasValue) items.Add((fv.PerfHalfYear.Value, 0.15));
        if (items.Count == 0) return null;
        var totalWt = items.Sum(i => i.wt);
        var blended = items.Sum(i => i.ret * i.wt) / totalWt;
        return ScoringCurves.Momentum12M(blended);
    }

    // ── Foundation & Opportunity blend ────────────────────────────────────────────

    /// <summary>
    /// Foundation &amp; Opportunity — leaf-level cross-cut composition.
    /// <para>
    /// Instead of averaging whole ring nodes, individual leaves are assigned to Foundation
    /// or Opportunity based on what they actually measure:
    /// </para>
    /// <list type="bullet">
    ///   <item><b>Foundation</b> ("Is this business worth owning?") — slow-moving, quarterly.
    ///     Profitability Power (25%), Balance Sheet Fortress (20%), Compounding Growth (20%),
    ///     Capital Efficiency (20%), Valuation Floor (15%).</item>
    ///   <item><b>Opportunity</b> ("Is NOW the right time to buy?") — fast-moving, daily.
    ///     Price Momentum (25%), Earnings Catalyst (20%), Smart Money Flow (20%),
    ///     Analyst Conviction (20%), Breakout Signals (15%).</item>
    /// </list>
    /// <para>Research backing: Novy-Marx 2013 (profitability), Fama-French 2015 (RMW/CMA),
    /// Piotroski 2000 (F-score), Sloan 1996 (accruals), Jegadeesh-Titman 1993 (momentum),
    /// Bernard-Thomas 1989 (PEAD), Lakonishok-Lee 2001 (insiders), Brav-Lehavy 2003 (PT revisions),
    /// O'Neil CAN SLIM 1988 (breakouts).</para>
    /// </summary>
    private static (double? Foundation, double? Opportunity,
        IReadOnlyList<ScoreDimension> FoundationDims, IReadOnlyList<ScoreDimension> OpportunityDims)
        ComputeFoundationOpportunity(
        ScoreDimension? quality, ScoreDimension? compoundingQuality, ScoreDimension? growth,
        ScoreDimension? momentum, ScoreDimension? smartMoney, ScoreDimension? conviction,
        ScoreDimension? estimateEngine, ScoreDimension? valueCatalyst, ScoreDimension? forwardMomentum)
    {
        // Extract a leaf's 0-100 score from a ring dimension by name
        static double? L(ScoreDimension? dim, string leafName) =>
            dim?.SubScores.FirstOrDefault(s => s.Name == leafName)?.Score;

        // Extract the full leaf ScoreDimension object (for SubScores in the new nodes)
        static ScoreDimension? Lf(ScoreDimension? dim, string leafName) =>
            dim?.SubScores.FirstOrDefault(s => s.Name == leafName);

        // Weighted blend with dynamic re-normalisation and missing-data penalty
        static double? Blend(params (double? Score, double Weight)[] inputs)
        {
            double total = 0, covered = 0, sum = 0;
            foreach (var (score, w) in inputs)
            {
                total += w;
                if (score.HasValue) { covered += w; sum += w * score.Value; }
            }
            if (covered < double.Epsilon) return null;
            var missing = (total - covered) / total;
            return Math.Round(sum / covered * (1.0 - Math.Pow(missing, 1.5)), 1);
        }

        // ── FOUNDATION — "Is this business worth owning?" ─────────────────────────
        // Sources: EDGAR filed data, Finviz structural, TipRanks fundamental.
        // Changes: quarterly (10-K/10-Q filings, annual ratios).

        // 1. Profitability Power (25%) — Novy-Marx 2013, Fama-French 2015 RMW
        var profitability = Blend(
            (L(quality, "GrossMargin"), 0.25),   // Filed GP/revenue — single best long-term predictor
            (L(quality, "NetMargin"), 0.20),   // Bottom-line efficiency
            (L(quality, "ReturnOnEquity"), 0.30),   // Capital returns — RMW factor
            (L(quality, "FcfMargin"), 0.25));  // Cash-backed earnings — Jensen 1986

        // 2. Balance Sheet Fortress (20%) — Piotroski 2000, Altman 1968
        var balanceSheet = Blend(
            (L(valueCatalyst, "PiotroskiSignal"), 0.35),  // 9-point financial health checklist
            (L(quality, "DebtTrend"), 0.30),  // Deleveraging = reducing distress risk
            (L(quality, "CurrentRatio"), 0.20),  // Liquidity sweet spot 1.5–2.5×
            (L(quality, "InterestCoverage"), 0.15)); // Debt service capacity

        // 3. Compounding Growth (20%) — Greenwald & Kahn 2005: growth backed by moat
        var compoundingGrowth = Blend(
            (L(growth, "RevenueCagr5Y") ?? L(growth, "RevenueCagr3Y"), 0.30),  // EDGAR revenue CAGR (5Y preferred, 3Y fallback)
            (L(growth, "EpsCagr5Y") ?? L(growth, "EpsCagr3Y"), 0.25),  // EDGAR EPS CAGR (5Y preferred, 3Y fallback)
            (L(quality, "GrossMarginTrend"), 0.25),  // Moat widening (Novy-Marx)
            (L(compoundingQuality, "FcfTrend"), 0.20)); // Compounding cash generation slope

        // 4. Capital Efficiency (20%) — Sloan 1996, Lynch 1989, Lev & Sougiannis 1996
        var capitalEfficiency = Blend(
            (L(compoundingQuality, "EarningsQuality"), 0.40),  // OCF/NI: accruals anomaly
            (L(compoundingQuality, "PegRatio"), 0.35),  // Growth at reasonable price
            (L(compoundingQuality, "RdIntensity"), 0.25)); // Moat investment intensity

        // 5. Valuation Floor (15%) — is the market pricing this sanely?
        var valuationFloor = Blend(
            (L(valueCatalyst, "PeRatio"), 0.40),  // Absolute valuation anchor
            (L(valueCatalyst, "FundamentalScore"), 0.35),  // TipRanks proprietary fundamental health
            (L(conviction, "InstitutionalOwnership"), 0.25)); // O'Neil: 40–70% sweet spot

        var foundation = Blend(
            (profitability, 0.25),
            (balanceSheet, 0.20),
            (compoundingGrowth, 0.20),
            (capitalEfficiency, 0.20),
            (valuationFloor, 0.15));

        // ── OPPORTUNITY — "Is NOW the right time to buy?" ─────────────────────────
        // Sources: Finviz technical, TipRanks flows, Zacks revisions, FINRA short data.
        // Changes: daily (price action, analyst events, insider filings).

        // 1. Price Momentum (25%) — Jegadeesh & Titman 1993, O'Neil CAN SLIM
        var priceMomentum = Blend(
            (L(momentum, "RsRating"), 0.30),  // 12M cross-sectional momentum rank
            (L(momentum, "SmaAlignment"), 0.25),  // SMA-20/50/200 trend alignment
            (L(momentum, "MultiFrameReturn"), 0.20),  // 1M/3M/6M blended return
            (L(momentum, "Rsi"), 0.15),  // RSI(14) sweet zone 40–65
            (L(momentum, "RelativeVolume"), 0.10)); // Breakout volume confirmation

        // 2. Earnings Catalyst (20%) — Bernard & Thomas 1989 PEAD, Chan et al. 1996
        var earningsCatalyst = Blend(
            (L(growth, "EpsSurprise"), 0.20),  // Latest beat magnitude
            (L(growth, "EpsBeatStreak"), 0.20),  // Execution recency
            (L(growth, "RevenueBeatStreak"), 0.10),  // Revenue execution recency
            (L(growth, "EpsGrowthAcceleration"), 0.25),  // O'Neil "A" criterion
            (L(estimateEngine, "EpsEstimateRevisionTrend"), 0.25)); // Street upgrading

        // 3. Smart Money Flow (20%) — Lakonishok & Lee 2001, Grinblatt & Titman 1993
        var smartMoneyFlow = Blend(
            (L(conviction, "InsiderActivity"), 0.25),  // Share-weighted insider buying
            (L(conviction, "HedgeFundAccumulation"), 0.25),  // 13F quarterly trend
            (L(smartMoney, "InvestorFlow"), 0.20),  // 7d/30d allocation shifts
            (L(momentum, "ShortVolumeTrend"), 0.15),  // FINRA SVR: shorts covering?
            (L(smartMoney, "OptionsSentiment"), 0.15)); // Put/call flow asymmetry

        // 4. Analyst Conviction (20%) — Womack 1996, Brav & Lehavy 2003
        var analystConviction = Blend(
            (L(conviction, "AnalystRatio"), 0.25),  // Asymmetric buy/hold/sell
            (L(conviction, "BestAnalystRatio"), 0.20),  // Quality-filtered consensus
            (L(estimateEngine, "PtRevisionVelocity"), 0.25),  // 90d PT direction
            (L(estimateEngine, "PtRevisionBurst"), 0.15),  // 14d post-earnings burst
            (L(estimateEngine, "AnalystUpside"), 0.15)); // Consensus PT vs price

        // 5. Breakout Signals (15%) — O'Neil CAN SLIM 1988, Asquith et al. 2005
        var breakoutSignals = Blend(
            (L(valueCatalyst, "52WHighProximity"), 0.25),  // Breakout zone (within 5% of high)
            (L(estimateEngine, "ZacksRankLevel"), 0.20),  // Estimate revision direction
            (L(smartMoney, "SmartScore"), 0.20),  // TipRanks composite + change
            (L(conviction, "ShortInterest"), 0.15),  // Contrarian: high SI = squeeze fuel
            (L(smartMoney, "ConsensusDrift"), 0.10),  // Buy-ratio trend direction
            (L(conviction, "NewsSentiment"), 0.10)); // Newsflow direction

        var opportunity = Blend(
            (priceMomentum, 0.25),
            (earningsCatalyst, 0.20),
            (smartMoneyFlow, 0.20),
            (analystConviction, 0.20),
            (breakoutSignals, 0.15));

        // ── Build sub-node ScoreDimensions for the detail page radar/bars ─────────

        static ScoreDimension Node(string name, string label, string desc, int order, double? score, double weight, params ScoreDimension?[] leaves) =>
            new(name, label, desc, order, score, weight, leaves.OfType<ScoreDimension>().ToArray());

        var fDims = new List<ScoreDimension>();
        if (profitability.HasValue)
            fDims.Add(Node("ProfitabilityPower", "Profitability", "Gross margin, net margin, ROE, FCF margin — Novy-Marx 2013, Fama-French RMW.", 0, profitability, 0.25,
                Lf(quality, "GrossMargin"), Lf(quality, "NetMargin"), Lf(quality, "ReturnOnEquity"), Lf(quality, "FcfMargin")));
        if (balanceSheet.HasValue)
            fDims.Add(Node("BalanceSheetFortress", "Balance Sheet", "Piotroski F-Score, debt trend, current ratio, interest coverage — Piotroski 2000.", 1, balanceSheet, 0.20,
                Lf(valueCatalyst, "PiotroskiSignal"), Lf(quality, "DebtTrend"), Lf(quality, "CurrentRatio"), Lf(quality, "InterestCoverage")));
        if (compoundingGrowth.HasValue)
            fDims.Add(Node("CompoundingGrowth", "Compounding Growth", "Revenue CAGR (5Y/3Y), EPS CAGR (5Y/3Y), gross margin trend, FCF trend — Greenwald & Kahn.", 2, compoundingGrowth, 0.20,
                Lf(growth, "RevenueCagr5Y") ?? Lf(growth, "RevenueCagr3Y"),
                Lf(growth, "EpsCagr5Y") ?? Lf(growth, "EpsCagr3Y"),
                Lf(quality, "GrossMarginTrend"), Lf(compoundingQuality, "FcfTrend")));
        if (capitalEfficiency.HasValue)
            fDims.Add(Node("CapitalEfficiency", "Capital Efficiency", "Earnings quality (OCF/NI), PEG ratio, R&D intensity — Sloan 1996, Lynch 1989.", 3, capitalEfficiency, 0.20,
                Lf(compoundingQuality, "EarningsQuality"), Lf(compoundingQuality, "PegRatio"), Lf(compoundingQuality, "RdIntensity")));
        if (valuationFloor.HasValue)
            fDims.Add(Node("ValuationFloor", "Valuation Floor", "P/E ratio, TipRanks fundamental score, institutional ownership — valuation sanity check.", 4, valuationFloor, 0.15,
                Lf(valueCatalyst, "PeRatio"), Lf(valueCatalyst, "FundamentalScore"), Lf(conviction, "InstitutionalOwnership")));

        var oDims = new List<ScoreDimension>();
        if (priceMomentum.HasValue)
            oDims.Add(Node("PriceMomentum", "Price Momentum", "RS Rating, SMA alignment, multi-frame return, RSI, relative volume — Jegadeesh & Titman 1993.", 0, priceMomentum, 0.25,
                Lf(momentum, "RsRating"), Lf(momentum, "SmaAlignment"), Lf(momentum, "MultiFrameReturn"), Lf(momentum, "Rsi"), Lf(momentum, "RelativeVolume")));
        if (earningsCatalyst.HasValue)
            oDims.Add(Node("EarningsCatalyst", "Earnings Catalyst", "EPS surprise, beat streak, growth acceleration, estimate revisions — Bernard & Thomas 1989.", 1, earningsCatalyst, 0.20,
                Lf(growth, "EpsSurprise"), Lf(growth, "EpsBeatStreak"), Lf(growth, "RevenueBeatStreak"), Lf(growth, "EpsGrowthAcceleration"), Lf(estimateEngine, "EpsEstimateRevisionTrend")));
        if (smartMoneyFlow.HasValue)
            oDims.Add(Node("SmartMoneyFlow", "Smart Money Flow", "Insider activity, hedge fund accumulation, investor flow, short volume, options — Lakonishok & Lee 2001.", 2, smartMoneyFlow, 0.20,
                Lf(conviction, "InsiderActivity"), Lf(conviction, "HedgeFundAccumulation"), Lf(smartMoney, "InvestorFlow"), Lf(momentum, "ShortVolumeTrend"), Lf(smartMoney, "OptionsSentiment")));
        if (analystConviction.HasValue)
            oDims.Add(Node("AnalystConviction", "Analyst Conviction", "Analyst ratio, best-analyst ratio, PT velocity, PT burst, analyst upside — Brav & Lehavy 2003.", 3, analystConviction, 0.20,
                Lf(conviction, "AnalystRatio"), Lf(conviction, "BestAnalystRatio"), Lf(estimateEngine, "PtRevisionVelocity"), Lf(estimateEngine, "PtRevisionBurst"), Lf(estimateEngine, "AnalystUpside")));
        if (breakoutSignals.HasValue)
            oDims.Add(Node("BreakoutSignals", "Breakout Signals", "52W high proximity, Zacks rank, SmartScore, short interest, consensus drift, news — O'Neil CAN SLIM.", 4, breakoutSignals, 0.15,
                Lf(valueCatalyst, "52WHighProximity"), Lf(estimateEngine, "ZacksRankLevel"), Lf(smartMoney, "SmartScore"), Lf(conviction, "ShortInterest"), Lf(smartMoney, "ConsensusDrift"), Lf(conviction, "NewsSentiment")));

        return (foundation, opportunity, fDims, oDims);
    }

    // ── ConvictionModifiers ───────────────────────────────────────────────────────

    /// <summary>
    /// Episodic bonus/penalty signals applied to ConvictionScore only.
    /// Foundation and Opportunity scores are never modified.
    /// <summary>
    /// Computes conviction modifiers (bonuses and penalties) based on episodic events that don't fit
    /// cleanly into structural pillar scores. When four-pillar data is available, checks Environment
    /// and Timing scores for refined signals.
    /// </summary>
    private static IReadOnlyList<ConvictionModifier> ComputeConvictionModifiers(
        StockAnalysisData data,
        ScoreDimension? quality,
        ScoreDimension? estimateEngine,
        ScoreDimension? forwardMomentum,
        FourPillarResult? fourPillar)
    {
        var context = ModifierContext.Create(data, quality, estimateEngine, forwardMomentum, fourPillar);
        var result = new List<ConvictionModifier>();

        // Bonuses
        CheckSqueezeSetup(context, result);
        CheckInsiderCluster(context, result);
        CheckPostEarningsCatalyst(context, result);
        CheckFoundationRising(context, result);
        CheckTrendConfirmed(context, result);

        // Sell signals / penalties
        CheckOverextensionRisk(context, result);
        CheckMomentumDivergence(context, result);
        CheckDistributionDays(context, result);
        CheckEarningsDue(context, result);
        CheckFoundationFalling(context, result);
        CheckAnalystCeiling(context, result);

        // Four-pillar specific
        CheckTimingEdgeExpired(context, result);
        CheckWeakFoundation(context, result);
        CheckLosingRecognition(context, result);
        CheckHostileEnvironment(context, result);

        return result;
    }

    private readonly record struct ModifierContext(
        double? ShortInterestPercent,
        int InsiderBuyCount,
        int RecentDistinctBuyers,
        bool ShortsIncreasing,
        double? EstimateEngineScore,
        double? PtBurst,
        double? LatestSurprise,
        double? Velocity,
        double? PriceMomentumScore,
        double? SmartMoneyScore,
        double? Rsi,
        double? HighDistance,
        double? PriceAboveTarget,
        double? ConsensusPriceTarget,
        int DistributionDayCount,
        DateOnly? NextEarningsDate,
        FourPillarResult? FourPillar)
    {
        internal static ModifierContext Create(
            StockAnalysisData data,
            ScoreDimension? quality,
            ScoreDimension? estimateEngine,
            ScoreDimension? forwardMomentum,
            FourPillarResult? fourPillar)
        {
            var tr = data.LatestTipRanks;
            var z = data.LatestZacks;
            var fv = data.LatestFinviz;
            var p = data.LatestPrice;

            var siPct = fv?.ShortFloat ?? (tr?.ShortInterestPercent is decimal si ? (double)si : null);
            var insiderBuyCount = data.InsiderTransactions.Count(t => t.TransactionType is "Buy");
            var (svr5, svr20) = StockScoringEngine.ComputeSvrAverages(data.ShortVolumeDaily);
            var shortsIncreasing = svr5.HasValue && svr20.HasValue && svr5.Value > svr20.Value;

            var recentBuyers = data.InsiderTransactions
                .Where(t => t.TransactionType is "Buy")
                .Select(t => t.InsiderName)
                .Where(n => n is not null)
                .Distinct()
                .Count();

            var consensusPt = tr?.AnalystPriceTarget is decimal apt ? (double)apt : (double?)null;
            var livePrice = p?.Close;
            var priceAbovePt = livePrice > 0 && consensusPt > 0
                ? ((double)livePrice - consensusPt) / consensusPt
                : (double?)null;

            var priceMomScore = forwardMomentum?.SubScores?.FirstOrDefault(s => s.Name == "PriceMomentum")?.Score
                               ?? quality?.SubScores?.FirstOrDefault(s => s.Name == "RsRating")?.Score;

            return new ModifierContext(
                ShortInterestPercent: siPct,
                InsiderBuyCount: insiderBuyCount,
                RecentDistinctBuyers: recentBuyers,
                ShortsIncreasing: shortsIncreasing,
                EstimateEngineScore: estimateEngine?.Score,
                PtBurst: StockScoringEngine.ComputePtRevisionBurst(data.AnalystRatings, new StockAnalysisOptions()),
                LatestSurprise: z?.EpsLatestSurprise is decimal surD ? (double)surD : null,
                Velocity: data.ScoreVelocity?.ScoreTrend,
                PriceMomentumScore: priceMomScore,
                SmartMoneyScore: forwardMomentum?.SubScores?.FirstOrDefault(s => s.Name == "SmartMoneyFlow")?.Score,
                Rsi: fv?.Rsi14,
                HighDistance: fv?.FiftyTwoWeekHighDistance,
                PriceAboveTarget: priceAbovePt,
                ConsensusPriceTarget: consensusPt,
                DistributionDayCount: ComputeDistributionDays(data.PriceHistory),
                NextEarningsDate: z?.NextEarningsDate,
                FourPillar: fourPillar);
        }
    }

    private static void CheckSqueezeSetup(in ModifierContext context, List<ConvictionModifier> result)
    {
        if (context.ShortInterestPercent >= 0.20 && context.InsiderBuyCount >= 1
            && context.EstimateEngineScore >= 60 && context.ShortsIncreasing)
        {
            result.Add(new ConvictionModifier(
                "SqueezeSetup", "Squeeze Setup", "🔥",
                $"Short float {context.ShortInterestPercent * 100:F0}% (rising SVR) + insider buying + strong estimates. Active short accumulation near a catalyst creates asymmetric squeeze risk.",
                +6, ConvictionSignalType.Buy));
        }
    }

    private static void CheckInsiderCluster(in ModifierContext context, List<ConvictionModifier> result)
    {
        if (context.InsiderBuyCount >= 3 && context.RecentDistinctBuyers >= 2)
        {
            result.Add(new ConvictionModifier(
                "InsiderCluster", "Insider Cluster", "🏦",
                $"{context.RecentDistinctBuyers} distinct insiders bought recently ({context.InsiderBuyCount} transactions). Cluster buying is the strongest insider signal (Lakonishok & Lee 2001).",
                +5, ConvictionSignalType.Accumulate));
        }
    }

    private static void CheckPostEarningsCatalyst(in ModifierContext context, List<ConvictionModifier> result)
    {
        if (context.LatestSurprise is not > 5.0 || context.PtBurst is not > 0.10)
            return;

        var displaySurprise = Math.Min(context.LatestSurprise.Value, 300.0);
        var suffix = context.LatestSurprise.Value > 300.0 ? "+" : "";
        int dynamicBonus = context.PtBurst >= 0.50 ? 6 : context.PtBurst >= 0.25 ? 4 : 2;
        result.Add(new ConvictionModifier(
            "PostEarningsCatalyst", "Post-Earnings Catalyst", "📈",
            $"EPS beat of {displaySurprise:F0}%{suffix} + analysts raised targets. Post-earnings drift is strongest in the first two weeks after a beat (Bernard & Thomas 1989).",
            dynamicBonus, ConvictionSignalType.Accumulate));
    }

    private static void CheckFoundationRising(in ModifierContext context, List<ConvictionModifier> result)
    {
        if (context.Velocity >= 0.15)
        {
            result.Add(new ConvictionModifier(
                "FoundationRising", "Foundation Rising", "📊",
                $"Overall ring score accelerating (+{context.Velocity:F2} pts/day over 20 days). Systematic multi-dimensional improvement is rare and highly predictive.",
                +3, ConvictionSignalType.Accumulate));
        }
    }

    private static void CheckTrendConfirmed(in ModifierContext context, List<ConvictionModifier> result)
    {
        if (context.Velocity >= 0.10
            && (context.PriceMomentumScore ?? 0) >= 72
            && (context.SmartMoneyScore ?? 0) >= 60)
        {
            result.Add(new ConvictionModifier(
                "TrendConfirmed", "Confirmed Trend", "🚀",
                $"Price momentum ({context.PriceMomentumScore:F0}), rising score velocity (+{context.Velocity:F2}/day) and smart money flow ({context.SmartMoneyScore:F0}) are all aligned. This compound pattern is the strongest multi-factor buy signal.",
                +6, ConvictionSignalType.Buy));
        }
    }

    private static void CheckOverextensionRisk(in ModifierContext context, List<ConvictionModifier> result)
    {
        int signals = 0;
        if (context.Rsi >= 70) signals++;
        if (context.HighDistance is >= -0.03) signals++;
        if (context.PriceAboveTarget >= 0) signals++;
        if (context.ShortsIncreasing) signals++;

        var environmentRisk = context.FourPillar?.EnvironmentScore < 20;
        if (environmentRisk is true) signals++;

        if (signals < 3) return;

        var details = new List<string>();
        if (context.Rsi >= 70) details.Add($"RSI={context.Rsi:F0}");
        if (context.HighDistance is >= -0.03) details.Add($"52W high dist={context.HighDistance * 100:F1}%");
        if (context.PriceAboveTarget >= 0) details.Add($"price {context.PriceAboveTarget * 100:F0}% above PT");
        if (context.ShortsIncreasing) details.Add("shorts rising");
        if (environmentRisk is true) details.Add($"Environment={context.FourPillar?.EnvironmentScore:F0}");

        int penalty = signals >= 4 ? -10 : -7;
        result.Add(new ConvictionModifier(
            "OverextensionRisk", "Overextension Risk", "🔻",
            $"Technical overextension: {string.Join(", ", details)}. " +
            $"Mean reversion is likely when {signals}/{(environmentRisk is true ? 5 : 4)} exhaustion signals fire simultaneously. " +
            $"Consider taking profits or tightening stops (Jegadeesh 1990 short-term reversal effect).",
            penalty, ConvictionSignalType.TakeProfit));
    }

    private static void CheckMomentumDivergence(in ModifierContext context, List<ConvictionModifier> result)
    {
        if (context.Velocity is <= 0 and >= -0.15
            && (context.PriceMomentumScore ?? 0) >= 65
            && context.Rsi >= 60)
        {
            result.Add(new ConvictionModifier(
                "MomentumDivergence", "Momentum Divergence", "⚡",
                $"Score velocity stalled ({context.Velocity:F2}/day) while price momentum remains elevated ({context.PriceMomentumScore:F0}). " +
                $"Divergence between fundamental trajectory and price often precedes corrections.",
                -4, ConvictionSignalType.ReducePosition));
        }
    }

    private static void CheckDistributionDays(in ModifierContext context, List<ConvictionModifier> result)
    {
        if (context.DistributionDayCount < 4) return;

        var severity = context.DistributionDayCount >= 6 ? ConvictionSignalType.Exit : ConvictionSignalType.ReducePosition;
        int penalty = context.DistributionDayCount >= 6 ? -9 : context.DistributionDayCount >= 5 ? -7 : -5;
        result.Add(new ConvictionModifier(
            "DistributionDays", "Distribution Days", "🏚️",
            $"{context.DistributionDayCount} distribution days in last 25 sessions. " +
            $"Institutions are unloading — volume confirms the selling is real, not retail noise (O'Neil CAN SLIM).",
            penalty, severity));
    }

    private static void CheckEarningsDue(in ModifierContext context, List<ConvictionModifier> result)
    {
        if (context.NextEarningsDate is not DateOnly earningsDate) return;

        var daysUntil = earningsDate.DayNumber - DateOnly.FromDateTime(DateTime.UtcNow).DayNumber;
        if (daysUntil is >= 0 and <= 7)
        {
            result.Add(new ConvictionModifier(
                "EarningsDue", "Earnings Due", "⚠️",
                $"Earnings in {daysUntil} day{(daysUntil == 1 ? "" : "s")}. Short-term binary risk; position sizing should account for potential gap up or down.",
                -4, ConvictionSignalType.EventRisk));
        }
    }

    private static void CheckFoundationFalling(in ModifierContext context, List<ConvictionModifier> result)
    {
        if (context.Velocity is not <= -0.15) return;

        var severity = context.Velocity <= -0.30 ? ConvictionSignalType.Exit : ConvictionSignalType.ReducePosition;
        int penalty = context.Velocity <= -0.30 ? -10 : -7;
        result.Add(new ConvictionModifier(
            "FoundationFalling", "Foundation Falling", "📉",
            $"Ring score in a downtrend ({context.Velocity:F2} pts/day). Systematic deterioration across multiple dimensions. " +
            (context.Velocity <= -0.30 ? "Thesis is likely broken — exit." : "Reduce position or tighten stops."),
            penalty, severity));
    }

    private static void CheckAnalystCeiling(in ModifierContext context, List<ConvictionModifier> result)
    {
        if (context.PriceAboveTarget >= 0.15)
        {
            result.Add(new ConvictionModifier(
                "AnalystCeiling", "Above Analyst Ceiling", "🎯",
                $"Price is {context.PriceAboveTarget * 100:F0}% above consensus PT (${context.ConsensusPriceTarget:F0}). " +
                $"When the street is this far behind, either PTs must rise fast or the price corrects (Womack 1996).",
                -5, ConvictionSignalType.TakeProfit));
        }
    }

    private static void CheckTimingEdgeExpired(in ModifierContext context, List<ConvictionModifier> result)
    {
        if (context.FourPillar?.TimingScore < 30)
        {
            result.Add(new ConvictionModifier(
                "TimingEdgeExpired", "Timing Edge Expired", "⏰",
                $"Timing score {context.FourPillar?.TimingScore:F0}. The fresh catalyst window has closed — " +
                $"edge duration is typically 5-10 days. Consider reducing position.",
                -6, ConvictionSignalType.ReducePosition));
        }
    }

    private static void CheckWeakFoundation(in ModifierContext context, List<ConvictionModifier> result)
    {
        if (context.FourPillar?.FoundationScore < 40)
        {
            result.Add(new ConvictionModifier(
                "WeakFoundation", "Weak Foundation", "⚠️",
                $"Foundation score {context.FourPillar?.FoundationScore:F0} (weak business quality). " +
                $"Profitability, financial health, or competitive position concerns. Higher risk — size position accordingly.",
                -8, ConvictionSignalType.ReducePosition));
        }
    }

    private static void CheckLosingRecognition(in ModifierContext context, List<ConvictionModifier> result)
    {
        if (context.FourPillar?.TrajectoryScore < 50)
        {
            result.Add(new ConvictionModifier(
                "LosingRecognition", "Losing Recognition", "📉",
                $"Trajectory score {context.FourPillar?.TrajectoryScore:F0}. Recognition is fading — " +
                $"estimates flat or down, funds may be selling. Watch for further deterioration.",
                -5, ConvictionSignalType.ReducePosition));
        }
    }

    private static void CheckHostileEnvironment(in ModifierContext context, List<ConvictionModifier> result)
    {
        if (context.FourPillar?.EnvironmentScore < 30)
        {
            result.Add(new ConvictionModifier(
                "HostileEnvironment", "Hostile Environment", "🌧️",
                $"Environment score {context.FourPillar?.EnvironmentScore:F0}. Market structure unsupportive — " +
                $"high volatility, distribution days, or risk-off sentiment. Reduce exposure until conditions improve.",
                -6, ConvictionSignalType.ReducePosition));
        }
    }

    /// <summary>
    /// Counts O'Neil distribution days within the last 25 trading sessions.
    /// A distribution day = price drops ≥ 0.2% on volume above the 50-day average.
    /// When 50-day average isn't computable (< 30 records), uses the median volume of available data.
    /// 4+ distribution days within 25 sessions = institutional selling pressure.
    /// </summary>
    private static int ComputeDistributionDays(IReadOnlyList<StockPrice> priceHistory)
    {
        if (priceHistory.Count < 5) return 0;

        // Compute volume baseline: average of all available records (up to 30)
        var avgVolume = priceHistory.Average(p => (double)p.Volume);
        if (avgVolume <= 0) return 0;

        // Count distribution days in the most recent 25 sessions
        var window = priceHistory.Take(25).ToList();
        int count = 0;

        for (int i = 0; i < window.Count - 1; i++)
        {
            var today = window[i];
            var yesterday = window[i + 1]; // list is most-recent-first, so i+1 is previous day

            if (yesterday.Close <= 0) continue;

            var changePercent = (double)(today.Close - yesterday.Close) / (double)yesterday.Close;
            var volumeAboveAvg = (double)today.Volume > avgVolume;

            if (changePercent <= -0.002 && volumeAboveAvg)
                count++;
        }

        return count;
    }
}
