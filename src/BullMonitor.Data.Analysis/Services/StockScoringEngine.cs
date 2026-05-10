using BullMonitor.Common.Utilities;
using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Configuration;
using BullMonitor.Data.Analysis.Models;
using static BullMonitor.Common.Utilities.CalculationUtilities;

namespace BullMonitor.Data.Analysis.Services;

/// <summary>
/// Pure, stateless scoring logic.  Engine factories return <see cref="ScoreDimension"/> nodes
/// directly; leaf scores are on a 0–100 scale.  <see cref="WeightedDimensionScore"/> re-normalises
/// weights dynamically when data is missing so the result is always a fair 0–100 regardless of
/// provider coverage.
/// </summary>
internal static class StockScoringEngine
{
    internal static (IReadOnlyList<ScoreDimension> Dimensions, decimal? RawPriceTarget, decimal? ExpectedPrice, int AnalystCount, int? DaysUntilEarnings, InvestmentProfile InvestmentProfile, int? EpsBeatStreak, int? RevenueBeatStreak, double? CompounderScore, double? CatalystScore, double? MomentumProfileScore) Compute(
        this StockAnalysisData data,
        StockAnalysisOptions options)
    {
        var z = data.LatestZacks;
        var tr = data.LatestTipRanks;
        var p = data.LatestPrice;

        // ── Short Volume Ratio signals — computed first; shared by ShortPressure and profile classification ──
        var (svr5, svr20) = ComputeSvrAverages(data.ShortVolumeDaily);
        double? svrTrend = svr5.HasValue && svr20.HasValue ? svr5.Value - svr20.Value : null;
        double? svrAcceleration = svr5.HasValue && svr20 > 0 ? svr5.Value / svr20.Value : null;

        // ── Snapshot dimensions ─────────────────────────────────────────────────
        var consensusDrift = ComputeConsensusDrift(data.ConsensusHistory);
        var analystConviction = ComputeAnalystConvictionDimension(tr, consensusDrift, options);
        var momentum = ComputeMomentumDimension(z, tr, p, data.RsRating, options);
        var fundamental = ComputeFundamentalDimension(z, tr, p, options);
        var income = ComputeIncomeDimension(z, tr, options);
        var sentiment = ComputeSentimentDimension(tr, options);
        var insiderActivity = ComputeInsiderActivityDimension(tr, data.InsiderTransactions, data.LatestPrice, options);
        var shortPressure = ComputeShortPressureDimension(
            tr?.ShortInterestPercent,
            data.PreviousTipRanks?.ShortInterestPercent,
            data.LatestFinraShortInterest?.ChangePercent,
            data.LatestFinraShortInterest?.DaysToCoverQuantity,
            svrTrend,
            svr5,
            options);

        // ── Time-series execution signals ─────────────────────────────────────────────
        var epsBeatStreak = ComputeEpsBeatStreak(data.EarningsHistory);
        var revenueBeatStreak = ComputeRevenueBeatStreak(data.EarningsHistory);
        var epsDispersionMultiplier = ComputeEpsDispersionMultiplier(data.EarningsHistory);
        var epsSurpriseAcceleration = ComputeEpsSurpriseAcceleration(data.EarningsHistory);
        var revenueSurpriseAcceleration = ComputeRevenueSurpriseAcceleration(data.EarningsHistory);
        var epsGrowthAcceleration = ComputeEpsGrowthAcceleration(data.EarningsHistory);
        var ptRevisionScore = ComputePtRevisionScore(data.AnalystRatings, options);
        var ptRevisionBurst = ComputePtRevisionBurst(data.AnalystRatings, options);
        var hedgeFundScore = ComputeHedgeFundScore(data.HedgeFundTrend);
        var optionsSentimentScore = ComputeOptionsSentimentScore(data.OptionsFlow);

        // PT purity: discount upside signal when gap widened due to price drop, not analyst revision.
        var lookbackPrice = data.PriceHistory.Count >= PriceTargetEngine.PurityLookbackDays
            ? data.PriceHistory[Math.Min(PriceTargetEngine.PurityLookbackDays - 1, data.PriceHistory.Count - 1)].Close
            : data.PriceHistory.Count > 0 ? data.PriceHistory[^1].Close : (decimal?)null;
        var ptPurity = lookbackPrice.HasValue && p?.Close > 0
            ? PriceTargetEngine.ComputePurity(data.AnalystRatings, p.Close, lookbackPrice.Value, DateOnly.FromDateTime(DateTime.UtcNow))
            : (double?)null;

        var growth = ComputeGrowthDimension(z, tr, p, epsGrowthAcceleration, ptPurity, options);
        var execution = ComputeExecutionDimension(
            epsBeatStreak, revenueBeatStreak, ptRevisionScore, ptRevisionBurst,
            hedgeFundScore, optionsSentimentScore, epsDispersionMultiplier,
            epsSurpriseAcceleration, revenueSurpriseAcceleration, options);

        // ── Overall — all 8 scored dimensions, linear pipeline, no post-hoc mutation ────────
        var overall = ComputeOverallDimension(
            analystConviction, momentum, fundamental, growth,
            sentiment, insiderActivity, execution, shortPressure, options);

        // Earnings risk penalty — quadratic taper across the configured window, discounted by
        // the EPS beat streak.  Consistent beaters (streak ≥ EarningsRiskMinBeatStreak) face no
        // penalty: for them an imminent earnings date is a catalyst, not a risk event.
        // Formula: beatFactor = max(0, 1 − streak × (1 / minBeatStreak))
        //   0 beats → full penalty   1 beat → 75 %   2 → 50 %   3 → 25 %   4+ → 0 %
        int? daysUntilEarnings = null;
        if (z?.NextEarningsDate is DateOnly earningsDate)
        {
            var daysRaw = earningsDate.DayNumber - DateOnly.FromDateTime(DateTime.UtcNow).DayNumber;
            if (daysRaw >= 0) daysUntilEarnings = daysRaw;
        }

        if (daysUntilEarnings is int due && due <= options.EarningsRiskWindowDays && overall is not null)
        {
            var window = (double)options.EarningsRiskWindowDays;
            var fraction = (window - due) / window;                  // 1.0 on eve, ~0 at window edge
            var beatFactor = Math.Max(0.0, 1.0 - (epsBeatStreak ?? 0) * (1.0 / options.EarningsRiskMinBeatStreak));
            var penalty = options.EarningsMaxPenaltyPct * fraction * fraction * beatFactor;
            overall = overall with { Score = Math.Round(overall.Score!.Value * (1.0 - penalty), 1) };
        }

        var (expectedPrice, rawPriceTarget, analystCount) = ComputeExpectedPrice(data, options);

        var hedgeFundAccumulating = IsHedgeFundAccumulating(data.HedgeFundTrend);
        var finraDaysToCover = data.LatestFinraShortInterest?.DaysToCoverQuantity;
        var profile = ClassifyInvestmentProfile(
            analystConviction, momentum, fundamental, growth, sentiment, insiderActivity, overall,
            shortPressure, epsBeatStreak, hedgeFundAccumulating, daysUntilEarnings, tr, data.RsRating,
            finraDaysToCover, svrTrend, svrAcceleration, options);

        var (compounderScore, catalystScore, momentumProfileScore) =
            ComputeProfileScores(analystConviction, momentum, fundamental, growth, sentiment, execution);

        // §6 Beta modifier: low-beta compounders get a quality premium; high-beta momentum
        // plays get a catalyst premium.  ±5 pt nudge — meaningful but not decisive alone.
        if (tr?.Beta is double beta)
        {
            if (beta < 0.8 && fundamental?.Score >= 65 && compounderScore.HasValue)
                compounderScore = Math.Min(100.0, compounderScore.Value + 5.0);
            if (beta > 1.5 && momentum?.Score >= 65 && catalystScore.HasValue)
                catalystScore = Math.Min(100.0, catalystScore.Value + 5.0);
        }

        List<ScoreDimension> dimensions =
        [
            .. new ScoreDimension?[] { overall, analystConviction, momentum, fundamental, growth, sentiment, insiderActivity, shortPressure, income, execution }
               .OfType<ScoreDimension>()
        ];

        return (dimensions, rawPriceTarget, expectedPrice, analystCount, daysUntilEarnings, profile, epsBeatStreak, revenueBeatStreak, compounderScore, catalystScore, momentumProfileScore);
    }

    /// <summary>
    /// Lightweight metadata extraction for the ring-engine path in
    /// <see cref="BullMonitor.Data.Analysis.Services.StockAnalysisService.MapToSummary"/>.
    /// Avoids running the full legacy dimension scoring; uses ring pillar/bridge dimensions
    /// to classify the investment profile so a single <see cref="FactorRingEngine.Compute"/>
    /// call suffices for the ranked-list hot path.
    /// </summary>
    internal static (decimal? RawPriceTarget,
                     decimal? ExpectedPrice,
                     int AnalystCount,
                     int? DaysUntilEarnings,
                     InvestmentProfile InvestmentProfile,
                     int? EpsBeatStreak,
                     int? RevenueBeatStreak,
                     double? InsiderActivityScore,
                     double? ShortPressureScore)
        ComputeMeta(this StockAnalysisData data, RingScoreResult ring, StockAnalysisOptions options)
    {
        var z = data.LatestZacks;
        var tr = data.LatestTipRanks;

        int? daysUntilEarnings = null;
        if (z?.NextEarningsDate is DateOnly earningsDate)
        {
            var daysRaw = earningsDate.DayNumber - DateOnly.FromDateTime(DateTime.UtcNow).DayNumber;
            if (daysRaw >= 0) daysUntilEarnings = daysRaw;
        }

        var (expectedPrice, rawPriceTarget, analystCount) = ComputeExpectedPrice(data, options);
        var epsBeatStreak = ComputeEpsBeatStreak(data.EarningsHistory);
        var revenueBeatStreak = ComputeRevenueBeatStreak(data.EarningsHistory);
        var hedgeFundAccumulating = IsHedgeFundAccumulating(data.HedgeFundTrend);
        var finraDaysToCover = data.LatestFinraShortInterest?.DaysToCoverQuantity;

        var (svr5, svr20) = ComputeSvrAverages(data.ShortVolumeDaily);
        double? svrTrend = svr5.HasValue && svr20.HasValue ? svr5.Value - svr20.Value : null;
        double? svrAcceleration = svr5.HasValue && svr20 > 0 ? svr5.Value / svr20.Value : null;

        // Compute insider activity and short pressure for the ring path.
        // These are not ring pillars but are needed for correct profile classification
        // (IsSqueezeSetup, IsMediumTermBuy) and to populate StockScores columns.
        var insiderDim = ComputeInsiderActivityDimension(
            tr, data.InsiderTransactions, data.LatestPrice, options);
        var shortPressureDim = ComputeShortPressureDimension(
            shortInterestPercent: tr?.ShortInterestPercent,
            previousShortInterestPercent: data.PreviousTipRanks?.ShortInterestPercent,
            finraChangePercent: data.LatestFinraShortInterest?.ChangePercent,
            finraDaysToCover: finraDaysToCover,
            svrTrend: svrTrend,
            svr5: svr5,
            options: options);

        // Map ring dimensions to the profile classifier's legacy-named parameters.
        // The ring pillar scores are on the same 0–100 scale so the configured thresholds remain meaningful.
        ScoreDimension? D(string name) => ring.RingDimensions.FirstOrDefault(d => d.Name == name);

        var profile = ClassifyInvestmentProfile(
            analystConviction: D("ConvictionPillar"),
            momentum: D("MomentumPillar"),
            fundamental: D("QualityPillar"),
            growth: D("GrowthPillar"),
            sentiment: D("SmartMoneyBridge"),
            insiderActivity: insiderDim,
            overall: ring.OverallRingScore,
            shortPressure: shortPressureDim,
            epsBeatStreak: epsBeatStreak,
            hedgeFundAccumulating: hedgeFundAccumulating,
            daysUntilEarnings: daysUntilEarnings,
            tipRanks: tr,
            rsRating: data.RsRating,
            finraDaysToCover: finraDaysToCover,
            svrTrend: svrTrend,
            svrAcceleration: svrAcceleration,
            options: options);

        return (rawPriceTarget, expectedPrice, analystCount, daysUntilEarnings, profile, epsBeatStreak, revenueBeatStreak,
                insiderDim?.Score, shortPressureDim?.Score);
    }

    // ── Analyst Conviction ────────────────────────────────────────────────────────
    // Sources: TipRanks consensus label (0.35), TipRanks asymmetric buy/hold/sell ratio (0.45),
    //          FMP + Yahoo Wall Street consensus averaged (0.20 reinforcement).
    //
    // ZacksRank removed: it encodes earnings estimate REVISION MOMENTUM, not analyst
    // sentiment — it belongs exclusively in Growth (ZacksRevisionMomentum leaf).
    //
    // Key design decisions:
    //   • Sell signals are asymmetrically penalised (default 2×): analysts rarely publish
    //     outright sell recommendations, so any sell carries an outsized warning.
    //   • Coverage is discounted via sqrt(total / reference): a clean 3/1/0 reading from
    //     4 analysts is clearly less reliable than a 16/4/2 reading from 22 analysts.
    //   • The calibrated label (35 %) anchors the blended score; the asymmetric ratio
    //     (45 %) shifts it to reward breadth and penalise sell-heavy distributions.

    private static ScoreDimension? ComputeAnalystConvictionDimension(
        TipRanksRating? t,
        double? consensusDrift,
        StockAnalysisOptions options)
    {
        // TipRanks: calibrated consensus label anchors the conviction reading
        double? tipRanksScore = ScoringCurves.ConsensusLabel(t?.AnalystConsensusLabel);

        // TipRanks: asymmetric buy/hold/sell ratio with coverage discount
        double? tipRanksConsensus = AsymmetricBuyRatio(
            t?.AnalystBuyCount,
            t?.AnalystHoldCount,
            t?.AnalystSellCount,
            options);

        // Consensus drift: buy-ratio change over ~90 days — improving consensus is more
        // actionable than a static reading; declining consensus is an early exit signal.
        double? driftScore = consensusDrift.HasValue ? ScoringCurves.ConsensusDrift(consensusDrift.Value) : null;

        ScoreDimension[] leaves =
        [
            Leaf("ConsensusLabel", "TipRanks calibrated consensus label (Strong Buy … Strong Sell)",            0, tipRanksScore,    0.30),
            Leaf("AnalystRatio",   "Asymmetric buy/hold/sell ratio with coverage discount",                      1, tipRanksConsensus, 0.45),
            Leaf("ConsensusDrift", "90-day buy-ratio trend: improving consensus is more actionable than static", 2, driftScore,       0.25),
        ];

        var score = WeightedDimensionScore(leaves);
        return score.HasValue
            ? new ScoreDimension("AnalystConviction", "Conviction",
                "Analyst buy/hold/sell conviction: TipRanks calibrated label (30 %), asymmetric ratio (45 %) and 90-day consensus drift trend (25 %). " +
                "FMP/Yahoo removed — TipRanks is the authoritative source. Sells penalised 2×; thin coverage discounted via √(n/12); improving consensus rewarded.",
                1, score, options.AnalystConvictionWeight, leaves)
            : null;
    }

    /// <summary>
    /// Asymmetric buy/hold/sell ratio with coverage discount. Accepts nullable counts so
    /// it serves both TipRanks (nullable entity columns) and FMP/Yahoo (non-nullable) callers.
    /// <para>
    /// Numerator = <c>buy + 0.5 × hold</c>: holds are weakly bullish.
    /// Denominator = <c>buy + hold + SellPenaltyFactor × sell</c>: each sell expands the
    /// denominator, pushing the score down monotonically.
    /// Coverage below <see cref="StockAnalysisOptions.AnalystCoverageReference"/> is discounted
    /// via <c>sqrt(total / reference)</c> so thin coverage cannot masquerade as high conviction.
    /// Returns <c>null</c> when any input is null or total is zero.
    /// </para>
    /// </summary>
    internal static double? AsymmetricBuyRatio(int? buy, int? hold, int? sell, StockAnalysisOptions options)
    {
        if (buy is null || hold is null || sell is null) return null;
        var total = buy.Value + hold.Value + sell.Value;
        if (total == 0) return null;

        var effectiveBuys = (double)buy.Value + 0.5 * hold.Value;
        var effectiveTotal = (double)buy.Value + hold.Value + options.SellPenaltyFactor * sell.Value;
        var normalized = effectiveBuys / effectiveTotal;
        var coverage = Math.Min(1.0, Math.Sqrt((double)total / options.AnalystCoverageReference));
        return normalized * coverage;
    }

    // ── Momentum ──────────────────────────────────────────────────────────────────
    // Sources: RS Rating percentile (0.40 configurable), SMA position + golden-cross (0.50),
    //          TipRanks technical score (0.40), 52-week range position (0.20),
    //          investor portfolio flows (0.15 / 0.12 / 0.10).
    //
    // PriceMomentum12M removed: it is the same signal as RS Rating (12M return), just
    // expressed as an absolute return instead of a market-relative percentile rank.
    // RS is strictly better (market-adjusted) so carrying both double-counted the factor.
    // The freed weight was redistributed to SMA, TechnicalScore and investor flows.
    //
    // RS weight configurable — when RS is null the coverage penalty is ~22 % of total (1.27),
    // capped by WeightedDimensionScore re-normalisation.

    private static ScoreDimension? ComputeMomentumDimension(
        ZacksRating? zackRating,
        TipRanksRating? tipranksRating,
        StockPrice? price,
        double? rsRating,
        StockAnalysisOptions options)
    {
        // RS Rating (percentile 1–100) → 0–1
        double? rsScore = rsRating.HasValue ? (rsRating.Value - 1.0) / 99.0 : null;

        double? currentPrice = null;
        if (price?.Close is decimal pc) currentPrice = (double)pc;
        else if (zackRating?.Last is decimal zl) currentPrice = (double)zl;

        // Trend alignment: SMA position (double-weight for 200d) + golden-cross bonuses
        // + 52W high proximity/breakout.  Proportional: covered pts / possible pts → [0,1].
        double? trendScore = currentPrice.HasValue
            ? ScoreTrendAlignment(tipranksRating, zackRating, currentPrice.Value)
            : null;

        // TipRanks Technical Score (0–100) → (0–1)
        double? technicalScore = tipranksRating?.TechnicalScore is int ts
            ? ts / 100.0
            : null;

        // TipRanks 12-month technical momentum signal.
        // Value may be a return fraction (0.25 = +25 %) or a percentage (25.0 = +25 %);
        // ScoringCurves.Momentum12M normalises both representations before scoring.
        double? momentum12mScore = tipranksRating?.TechnicalMomentum12M is double m12
            ? ScoringCurves.Momentum12M(m12)
            : null;

        // Technical indicator consensus: oscillators + moving averages + summary buy/neutral/sell votes.
        // Uses the same asymmetric formula as analyst conviction so sells are penalised proportionally.
        double? indicatorConsensus = AsymmetricBuyRatio(
            tipranksRating?.TechnicalBuyCount,
            tipranksRating?.TechnicalNeutralCount,
            tipranksRating?.TechnicalSellCount,
            options);

        // Smart Money Flow:
        // 30-day (sustained direction, 40 %) investor portfolio allocation changes.
        // Computed inline to preserve sub-percent precision in the [0,1] range.
        // Coverage penalty mirrors WeightedDimensionScore: 1 − missingFraction^1.5.
        double? investor7dScore = tipranksRating?.InvestorChange7Days is double c7 ? NormaliseInvestorFlow(c7) : null;
        double? investor30dScore = tipranksRating?.InvestorChange30Days is double c30 ? NormaliseInvestorFlow(c30) : null;
        double? smartMoneyFlow = (investor7dScore, investor30dScore) switch
        {
            ({ } d7, { } d30) => d7 * 0.60 + d30 * 0.40,
            ({ } d7, null) => d7 * (1.0 - Math.Pow(0.40, 1.5)),
            (null, { } d30) => d30 * (1.0 - Math.Pow(0.60, 1.5)),
            _ => (double?)null,
        };

        ScoreDimension[] leaves =
        [
            Leaf("RsRating",        "Percentile rank of 12-month price performance vs all tracked stocks. Market-adjusted: a +10 % gain in a flat market scores higher than +10 % when peers are up 30 %. 80+ = top-quintile outperformer.",
                 0, rsScore,        options.RsMomentumWeight),
            Leaf("TrendAlignment",  "SMA-21/50/200 position (SMA-200 weighted ×2 as the primary trend anchor) plus golden-cross bonuses (SMA-21>SMA-50 and SMA-50>SMA-200), capped by 52-week high proximity (+1 pt within 3 %) and confirmed breakout (+1 pt above 52W high). Score is proportional: covered pts / total possible pts.",
                 1, trendScore,     0.45),
            Leaf("TechnicalScore",      "TipRanks composite technical score 0–100 incorporating breadth, trend and short-term momentum indicators.",
                 2, technicalScore,      0.20),
            Leaf("Momentum12M",          "TipRanks 12-month technical momentum signal: sustained return trend independent of the RS rating universe percentile. Strong returns score high; negative-returning stocks score near zero.",
                 3, momentum12mScore,    0.25),
            Leaf("SmartMoneyFlow",       "Weighted investor portfolio allocation flow: 7-day near-term change (60 %) + 30-day sustained direction (40 %). Maps ±5 % range to 0–100; positive when institutional and retail money is rotating into the stock.",
                 4, smartMoneyFlow,      0.20),
            Leaf("IndicatorConsensus",   "Asymmetric buy/neutral/sell ratio across all technical oscillator and moving-average indicators (same formula as analyst conviction — sells penalised 2×). Positive reading confirms technical breadth.",
                 5, indicatorConsensus,  0.20),
        ];

        var score = WeightedDimensionScore(leaves);
        return score.HasValue
            ? new ScoreDimension("Momentum", "Momentum",
                "Price trend strength: RS Rating (market-adjusted 12M percentile rank), trend alignment (SMA-21/50/200 position + golden-cross + 52W high breakout detection), TipRanks Technical Score, 12M momentum signal, and smart-money investor flow (7d + 30d).",
                2, score, options.MomentumWeight, leaves)
            : null;
    }

    // ── Fundamental ───────────────────────────────────────────────────────────────
    // Sources: P/E ratio (0.25), PEG ratio (0.20), P/B ratio (0.10), P/S ratio (0.10),
    //          Return on Equity (0.20), TipRanks fundamental score (0.20).
    // P/S added: fills the scoring gap for loss-making companies where P/E is null/negative.

    private static ScoreDimension? ComputeFundamentalDimension(ZacksRating? z, TipRanksRating? t, StockPrice? p, StockAnalysisOptions options)
    {
        // Live P/E: recompute from today's close ÷ EPS TTM so the ratio moves daily with
        // price rather than waiting for TipRanks to republish it next quarter.
        // Falls back to TipRanks stored P/E, then Zacks forward P/E when EPS TTM is unavailable.
        var livePe = p?.Close > 0 && t?.EpsTtm is double epsTtm && epsTtm > 0
            ? (double)p.Close / epsTtm
            : (double?)null;
        var pe = livePe ?? t?.Pe ?? (z?.ForwardPeRatio is decimal fpe ? (double)fpe : (double?)null);
        double? peScore = pe.HasValue ? ScoringCurves.PeRatio(pe.Value) : null;
        double? pegScore = t?.PegRatio is double peg ? ScoringCurves.PegRatio(peg) : null;
        double? pbScore = t?.PriceToBook is double pb ? ScoringCurves.PriceToBook(pb) : null;
        double? psScore = t?.PriceToSales is double ps ? ScoringCurves.PriceToSales(ps) : null;
        // TipRanks stores ReturnOnEquity as a decimal fraction (e.g. 1.234 = 123.4 %);
        // the scoring curve expects a percentage value -- multiply by 100 to convert.
        double? roeScore = t?.ReturnOnEquity is double roe ? ScoringCurves.ReturnOnEquity(roe * 100.0) : null;

        // TipRanks FundamentalScore (0–100) → (0–1)
        double? tipFundScore = t?.FundamentalScore is double fs ? fs / 100.0 : null;

        // Price / FCF: fetched from stock-aianalyst fundamentals.priceFreeCashFlowRatio.
        double? pfcfScore = t?.PriceFreeCashFlowRatio is double pfcf ? ScoringCurves.PriceFCF(pfcf) : null;

        // Quality Margins: average of available net margin, gross margin and ROA curves.
        // StatNetMargin / StatGrossMargin / StatReturnOnAssets are stored as fractions (e.g. 0.15 = 15 %).
        var marginScores = new List<double>(3);
        if (t?.StatNetMargin is double nm) marginScores.Add(ScoringCurves.NetMargin(nm));
        if (t?.StatGrossMargin is double gm) marginScores.Add(ScoringCurves.GrossMargin(gm));
        if (t?.StatReturnOnAssets is double roa2) marginScores.Add(ScoringCurves.ReturnOnAssets(roa2));
        double? qualityMarginsScore = marginScores.Count > 0 ? marginScores.Average() : null;

        ScoreDimension[] leaves =
        [
            Leaf("PeRatio",             "Price-to-earnings ratio scoring curve",                                              0, peScore,      0.25),
            Leaf("PegRatio",            "Price/earnings-to-growth (PEG < 1 is the Peter Lynch sweet spot)",                   1, pegScore,     0.20),
            Leaf("PriceToBook",         "Price-to-book ratio (< 1 = trading below asset value)",                              2, pbScore,      0.05),
            Leaf("PriceToSales",        "Price-to-sales ratio — useful when P/E is negative; sweet spot 1–2× for most industries", 3, psScore, 0.10),
            Leaf("ReturnOnEquity",      "Return on equity % (20–50 % is peak for quality businesses)",                        4, roeScore,     0.20),
            Leaf("TipRanksFundamental", "TipRanks proprietary fundamental score 0–100",                                       5, tipFundScore, 0.05),
            Leaf("PriceFCF",            "Price / free-cash-flow ratio — superior valuation signal when earnings include non-cash items", 6, pfcfScore, 0.10),
            Leaf("QualityMargins",      "Composite quality margin score: average of net margin, gross margin and return-on-assets curves — signals pricing power and operational efficiency", 7, qualityMarginsScore, 0.15),
        ];

        var score = WeightedDimensionScore(leaves);
        return score.HasValue
            ? new ScoreDimension("Fundamental", "Fundamental",
                "Valuation quality: P/E, PEG, Price/Book, Price/Sales, Return on Equity, TipRanks Fundamental Score and Price/FCF. P/S and P/FCF fill the gap when earnings are negative.",
                3, score, options.FundamentalWeight, leaves)
            : null;
    }

    // ── Growth ────────────────────────────────────────────────────────────────────
    // Sources: Zacks rank revision momentum (0.20), forward EPS growth (0.25),
    //          revenue growth (0.20), analyst upside % (0.20), EPS surprise (0.15).
    //
    // ZacksRank is fundamentally an earnings estimate REVISION MOMENTUM signal —
    // Rank 1 means analysts are actively raising estimates; Rank 3 means neutral.

    private static ScoreDimension? ComputeGrowthDimension(ZacksRating? z, TipRanksRating? t, StockPrice? p, double? epsGrowthAcceleration, double? ptPurity, StockAnalysisOptions options)
    {
        // Zacks Rank 1 (Strong Buy revisions) → 1.0, Rank 5 (Strong Sell revisions) → 0.0
        double? zacksRankScore = z?.ZacksRank is byte rank ? (5.0 - rank) / 4.0 : null;

        double? epsGrowthScore = null;
        if (z?.EpsCurrentYearEstimate is decimal curr && z.EpsNextYearEstimate is decimal next && curr != 0)
        {
            var growth = (double)(next - curr) / Math.Abs((double)curr);
            epsGrowthScore = ScoringCurves.EpsGrowth(growth);
        }

        double? revenueGrowthScore = t?.RevenueGrowth is double rg ? ScoringCurves.RevenueGrowth(rg) : null;

        // Live analyst upside: recompute from stored consensus PT vs today's close so
        // the signal shifts daily with price rather than waiting for TipRanks republication.
        // Falls back to TipRanks-stored upside when no live price is available.
        var liveUpside = p?.Close > 0 && t?.AnalystPriceTarget is decimal pt
            ? (double)((pt - p.Close) / p.Close)
            : (double?)null;
        double? upsideScore = (liveUpside ?? t?.AnalystUpsidePercent) is double up
            ? ScoringCurves.AnalystUpside(up) : null;

        // Discount upside score when PT purity < 0.5 — gap widened because price dropped,
        // not because analysts raised targets. Linear discount: purity 0.5→1.0 = full score,
        // purity 0.0 = 50% of score (floor at 0.5 to avoid zeroing a genuine revision signal).
        if (upsideScore.HasValue && ptPurity.HasValue && ptPurity.Value < 0.5)
        {
            var discountFactor = 0.5 + ptPurity.Value; // range [0.5, 1.0]
            upsideScore *= discountFactor;
        }
        double? surpriseScore = z?.EpsLatestSurprise is decimal s ? ScoringCurves.EpsSurprise((double)s) : null;

        // EPS growth acceleration: OLS slope of YoY EPS growth rates across recent quarters.
        // Positive slope = O'Neil "A" criterion (accelerating earnings) — one of the most
        // empirically validated GARP signals.  Scored via GrowthAcceleration curve.
        double? growthAccelScore = epsGrowthAcceleration.HasValue
            ? ScoringCurves.GrowthAcceleration(epsGrowthAcceleration.Value)
            : null;

        ScoreDimension[] leaves =
        [
            Leaf("ZacksRevisionMomentum", "Zacks rank as EPS estimate revision momentum signal",                0, zacksRankScore,     0.15),
            Leaf("EpsGrowth",             "Forward EPS growth from current to next year estimate",             1, epsGrowthScore,     0.22),
            Leaf("EpsGrowthAcceleration", "OLS slope of YoY EPS growth rates (O'Neil 'A' criterion) — accelerating earnings growth is the most reliable GARP signal",
                                                                                                               2, growthAccelScore,  0.15),
            Leaf("RevenueGrowth",         "Year-over-year revenue growth rate",                               3, revenueGrowthScore, 0.18),
            Leaf("AnalystUpside",         "Analyst consensus price target upside from current price",         4, upsideScore,        0.20),
            Leaf("EpsSurprise",           "Latest EPS actual vs estimate surprise",                           5, surpriseScore,      0.10),
        ];

        var score = WeightedDimensionScore(leaves);
        return score.HasValue
            ? new ScoreDimension("Growth", "Growth",
                "Forward earnings and revenue trajectory: Zacks revision momentum (15 %), EPS growth (22 %), EPS growth acceleration — O'Neil 'A' criterion (15 %), revenue growth (18 %), analyst upside (20 %), EPS surprise (10 %).",
                4, score, options.GrowthWeight, leaves)
            : null;
    }

    // ── Income ────────────────────────────────────────────────────────────────────
    // Sources: dividend yield curve (0.50), stability proxy (0.30), payout sustainability (0.20).
    // Excluded from OverallScore — kept as a separate signal for income investors.

    private static ScoreDimension? ComputeIncomeDimension(ZacksRating? z, TipRanksRating? t, StockAnalysisOptions options)
    {
        // Prefer forward yield (based on next expected dividend) over trailing yield;
        // both are stored as decimal percentages (e.g. 0.0288 = 2.88 % forward yield from TipRanks
        // or 3.5 % as a raw percent from Zacks).
        double? yield = null;
        if (z?.DividendYield is decimal dy) yield = (double)dy;
        else if (t?.YieldForward is double yf && yf > 0) yield = yf * 100.0;  // fraction → percent
        else if (t?.Yield is double ty) yield = ty;
        double? yieldScore = yield.HasValue ? ScoringCurves.DividendYield(yield.Value) : null;

        // Stability: Zacks Rank (lower = more stable) + inverse volatility
        double? stabilityScore = null;
        if (z is not null)
        {
            double sum = 0; int cnt = 0;
            if (z.ZacksRank is byte rank) { sum += (5.0 - rank) / 4.0; cnt++; }
            if (z.Volatility is decimal vol && vol > 0) { sum += Math.Max(0.0, 1.0 - (double)vol / 100.0); cnt++; }
            if (cnt > 0) stabilityScore = sum / cnt;
        }

        // Payout sustainability: prefer payout ratio curve when available;
        // fall back to trailing EPS positivity as a binary proxy.
        double? sustainScore = null;
        if (t?.PayoutRatio is double pr)
            sustainScore = ScoringCurves.PayoutRatio(pr * 100.0);
        else if (z?.TrailingEps is decimal eps) sustainScore = eps > 0 ? 0.8 : 0.1;
        else if (t?.EpsTtm is double epsT) sustainScore = epsT > 0 ? 0.8 : 0.1;

        ScoreDimension[] leaves =
        [
            Leaf("DividendYield",        "Annual dividend yield scoring curve (sweet spot 4–6 %)",                         0, yieldScore,    0.50),
            Leaf("Stability",            "Zacks rank stability and inverse price volatility combined",                     1, stabilityScore, 0.30),
            Leaf("PayoutSustainability", "Trailing EPS positivity as dividend payout sustainability proxy",                2, sustainScore,  0.20),
        ];

        var score = WeightedDimensionScore(leaves);
        return score.HasValue
            ? new ScoreDimension("Income", "Income",
                "Dividend attractiveness and payout sustainability. Excluded from Overall so non-dividend growth stocks are not penalised.",
                8, score, 0, leaves)
            : null;
    }

    // ── Sentiment ─────────────────────────────────────────────────────────────────
    // Sources: TipRanks SmartScore (0.35), news sentiment (0.25),
    //          blogger signal (0.20), investor activity (0.20).

    private static ScoreDimension? ComputeSentimentDimension(TipRanksRating? t, StockAnalysisOptions options)
    {
        if (t is null) return null;

        // SmartScore 1–10 → 0–1
        double? smartScore = t.SmartScore is int ss ? (ss - 1) / 9.0 : null;

        var countFactor = BloggerCountFactor(t.BloggerPositiveCount, t.BloggerNegativeCount);

        // News: apply buzz amplification first, then scale by blogger count confidence
        double? newsScore = null;
        if (t.NewsSentimentScore is double nss)
        {
            var adjusted = t.NewsBuzzRatio is double buzz && buzz > 1.0 && nss > 0.5
                ? Math.Min(1.0, nss * 1.1)
                : nss;
            newsScore = adjusted * countFactor;
        }

        // Blogger positive ratio scaled by coverage confidence
        double? blogScore = t.BloggerRatioPositive is double br ? br * countFactor : null;

        // Investor score 0–1 (investor change signals are captured in momentum)
        double? investorScore = t.InvestorScore is double inv ? inv : null;

        ScoreDimension[] leaves =
        [
            Leaf("SmartScore",       "TipRanks SmartScore 1–10 mapped to 0–1",                                          0, smartScore,    0.35),
            Leaf("NewsSentiment",    "News sentiment adjusted for buzz and blogger coverage confidence",                  1, newsScore,     0.25),
            Leaf("BloggerSignal",    "Positive blogger ratio scaled by blogger opinion count confidence",                 2, blogScore,     0.20),
            Leaf("InvestorActivity", "TipRanks investor sentiment score 0–1",                                            3, investorScore, 0.20),
        ];

        var score = WeightedDimensionScore(leaves);
        return score.HasValue
            ? new ScoreDimension("Sentiment", "Sentiment",
                "Crowd intelligence from TipRanks: SmartScore, news sentiment (buzz-amplified, blogger-count-scaled), blogger signal and retail investor activity score.",
                5, score, options.SentimentWeight, leaves)
            : null;
    }

    /// <summary>
    /// Sliding-scale confidence multiplier based on the absolute count of blogger opinions.
    /// count ≤ 3 → 0.60 (floor);  count ≥ 15 → 1.00 (full confidence).
    /// </summary>
    private static double BloggerCountFactor(int? positiveCount, int? negativeCount)
    {
        var total = (positiveCount ?? 0) + (negativeCount ?? 0);
        if (total <= 0) return 0.6;
        var t = Math.Clamp((total - 3.0) / 12.0, 0.0, 1.0);
        return 0.6 + 0.4 * Math.Sqrt(t);
    }

    /// <summary>
    /// Scores SMA alignment: price vs each of SMA-21/50/200 (1 pt each), plus golden-cross
    /// bonuses when a faster SMA is above a slower SMA (1 pt each) — max 5 pts total.
    /// </summary>
    /// <summary>
    /// Unified trend alignment score.
    /// SMA-200 is double-weighted (the primary trend anchor), SMA-50 and SMA-21 add one point
    /// each, golden-cross relationships add one point each, and proximity to / break above the
    /// 52-week high adds one point each.  Score = covered_pts / possible_pts → [0, 1].
    /// Proportional scoring ensures missing data reduces the signal rather than zeroing it.
    /// </summary>
    private static double? ScoreTrendAlignment(TipRanksRating? tr, ZacksRating? z, double price)
    {
        if (tr is null) return null;
        int pts = 0, possible = 0;

        // SMA position — SMA-200 is the major trend anchor; weight it ×2.
        if (tr.TechnicalSma200 is double sma200) { possible += 2; if (price > sma200) pts += 2; }
        if (tr.TechnicalSma50 is double sma50) { possible++; if (price > sma50) pts++; }
        if (tr.TechnicalSma21 is double sma21) { possible++; if (price > sma21) pts++; }

        // Golden-cross bonuses — short-term cross and major cross scored independently.
        if (tr.TechnicalSma21 is double gc21 && tr.TechnicalSma50 is double gc50) { possible++; if (gc21 > gc50) pts++; }
        if (tr.TechnicalSma50 is double mc50 && tr.TechnicalSma200 is double mc200) { possible++; if (mc50 > mc200) pts++; }

        // 52-week high proximity — breakout territory is distinctly bullish.
        if (z?.FiftyTwoWeekHigh is decimal fwkHigh && fwkHigh > 0)
        {
            var high = (double)fwkHigh;
            possible += 2;
            if (price >= high * 0.97) pts++;  // within 3 % of 52W high
            if (price >= high) pts++;  // at or above 52W high (confirmed breakout)
        }

        return possible > 0 ? (double)pts / possible : null;
    }

    /// <summary>
    /// Normalises a portfolio flow fraction (e.g. 0.02 = +2 %) to a 0–1 score.
    /// Maps [−5 %, +5 %] linearly: −5 % → 0.0, neutral → 0.5, +5 % → 1.0.
    /// </summary>
    internal static double NormaliseInvestorFlow(double change) =>
        Math.Clamp((change + 0.05) / 0.10, 0.0, 1.0);

    // ── Execution signals ─────────────────────────────────────────────────────────
    // Derived from the four time-series tables.  Null when no data is available.

    /// <summary>
    /// Counts consecutive quarters where <c>EpsSurprisePercent &gt; 0</c>, walking
    /// most-recent-first.  Returns null when no earnings history is available.
    /// </summary>
    internal static int? ComputeEpsBeatStreak(IReadOnlyList<TipRanksEarningsRecord> records)
    {
        if (records.Count == 0) return null;
        var streak = 0;
        foreach (var r in records.OrderByDescending(r => r.FiscalYear).ThenByDescending(r => r.FiscalQuarter))
        {
            // Skip future quarters that have not yet been reported (null surprise).
            if (!r.EpsSurprisePercent.HasValue) continue;
            if (r.EpsSurprisePercent > 0) streak++;
            else break;
        }
        return streak;
    }

    /// <summary>
    /// Counts consecutive quarters where <c>RevenueSurprisePercent &gt; 0</c>, walking
    /// most-recent-first.  Returns null when no revenue surprise data is available.
    /// </summary>
    internal static int? ComputeRevenueBeatStreak(IReadOnlyList<TipRanksEarningsRecord> records)
    {
        if (records.Count == 0) return null;
        if (!records.Any(r => r.RevenueSurprisePercent.HasValue)) return null;
        var streak = 0;
        foreach (var r in records.OrderByDescending(r => r.FiscalYear).ThenByDescending(r => r.FiscalQuarter))
        {
            // Skip future quarters that have not yet been reported (null surprise).
            if (!r.RevenueSurprisePercent.HasValue) continue;
            if (r.RevenueSurprisePercent > 0) streak++;
            else break;
        }
        return streak;
    }
    /// <summary>
    /// Computes an EPS estimate reliability multiplier for the beat-streak leaf.
    /// Uses the standard deviation of recent <c>EpsSurprisePercent</c> values as a proxy for
    /// analyst estimate uncertainty: tight estimates (low std) boost the streak signal;
    /// noisy estimates (high std) reduce confidence.
    /// <para>Maps std → multiplier via a linear ramp: 0 → 1.20, 0.15 → 1.00, 0.30 → 0.80, 0.50+ → 0.60.</para>
    /// Returns 1.0 (neutral) when fewer than 3 reported quarters are available.
    /// </summary>
    private static double ComputeEpsDispersionMultiplier(IReadOnlyList<TipRanksEarningsRecord> records)
    {
        var surprises = records
            .Where(r => r.EpsSurprisePercent.HasValue)
            .OrderByDescending(r => r.FiscalYear).ThenByDescending(r => r.FiscalQuarter)
            .Take(8)
            .Select(r => r.EpsSurprisePercent!.Value)
            .ToList();

        if (surprises.Count < 3) return 1.0;

        var mean = surprises.Average();
        var variance = surprises.Sum(s => (s - mean) * (s - mean)) / surprises.Count;
        var std = Math.Sqrt(variance);

        // Linear ramp: std=0 → 1.20 (very tight → boost); std≥0.50 → 0.60 (very noisy → reduce).
        return Math.Clamp(1.20 - std * 1.20, 0.60, 1.20);
    }

    /// <summary>
    /// Computes a quality-weighted PT revision composite on [0, 1].
    /// Each revision within <paramref name="options"/>.<see cref="StockAnalysisOptions.PtRevisionWindowDays"/>
    /// contributes a signed percentage change — positive for raises, negative for cuts —
    /// capped at ±30 % to prevent outliers dominating.  The per-revision weight is the
    /// analyst's <see cref="TipRanksAnalystRating.AnalystSuccessRate"/> (default 0.5 when unknown).
    /// The quality-weighted average is then normalised from [−0.30, +0.30] → [0, 1]
    /// where 0.5 = net neutral, &gt;0.5 = net raises, &lt;0.5 = net cuts.
    /// Returns null when no qualifying revisions exist in the window.
    /// </summary>
    internal static double? ComputePtRevisionScore(
        IReadOnlyList<TipRanksAnalystRating> ratings,
        StockAnalysisOptions options) =>
        ComputePtRevisionScoreWithWindow(ratings, options.PtRevisionWindowDays, minRevisions: 1, options);

    /// <summary>
    /// 14-day post-earnings burst window. Requires at least 2 qualifying revisions to fire so
    /// a single analyst outlier cannot dominate. Uses the same quality-weighted formula as the
    /// 90-day velocity signal but anchored to the immediate post-earnings reaction window where
    /// rapid consensus shifts carry the highest predictive power.
    /// </summary>
    internal static double? ComputePtRevisionBurst(
        IReadOnlyList<TipRanksAnalystRating> ratings,
        StockAnalysisOptions options) =>
        ComputePtRevisionScoreWithWindow(ratings, options.PtRevisionBurstWindowDays, minRevisions: 2, options);

    /// <summary>
    /// Shared quality-weighted PT revision computation with exponential time decay.
    /// <para>
    /// A hard date cutoff is intentionally <b>not</b> used. Analyst price targets are valid
    /// for the duration of their 12-month horizon: a December target is still the analyst's
    /// live opinion in February even if they have not yet reiterated. Instead of excluding
    /// older revisions, their contribution fades exponentially — <paramref name="windowDays"/>
    /// is the 1/e halflife, so a revision exactly that old carries ≈37 % of a fresh one's
    /// weight. This means the 90-day velocity signal still skews heavily toward recent raises
    /// and cuts, while a meaningful December revision does not vanish completely when viewed
    /// from April.
    /// </para>
    /// <para>
    /// Hard expiry: ratings older than 548 days (18 months) are excluded entirely.
    /// A 12-month price target whose horizon has elapsed by 6 months carries no actionable
    /// information and should not dilute the signal.
    /// </para>
    /// </summary>
    private static double? ComputePtRevisionScoreWithWindow(
        IReadOnlyList<TipRanksAnalystRating> ratings,
        int windowDays,
        int minRevisions,
        StockAnalysisOptions options)
    {
        // 18-month hard expiry: beyond this a 12-month PT has clearly elapsed.
        var today = DateOnly.FromDateTime(DateTime.Today);
        var hardExpiry = today.AddDays(-548);

        double numerator = 0.0;
        double denominator = 0.0;
        int qualifyingCount = 0;

        foreach (var r in ratings.Where(r => r.Date >= hardExpiry))
        {
            if (r.PriceTarget is not decimal pt) continue;

            // Time decay: windowDays is the 1/e halflife.
            // A revision made exactly windowDays ago carries exp(-1) ≈ 37 % of a fresh one.
            // Revisions inside the window dominate; older ones fade but still contribute.
            var daysOld = Math.Max(0, today.DayNumber - r.Date.DayNumber);
            var timeDecay = Math.Exp(-(double)daysOld / windowDays);

            double quality = ComputeAnalystQualityScore(r.AnalystSuccessRate, r.AnalystAvgReturn) / 100.0 * timeDecay;

            double signedPct;
            if (r.PreviousPriceTarget is decimal prev && prev != 0m)
            {
                signedPct = Math.Clamp((double)((pt - prev) / prev), -0.30, 0.30);
            }
            else
            {
                signedPct = r.Action?.ToLowerInvariant() switch
                {
                    "upgraded" => 0.07,
                    "downgraded" => -0.07,
                    "initiated" => 0.03,
                    _ => 0.0,
                };
                if (signedPct == 0.0) continue;
            }

            numerator += quality * signedPct;
            denominator += quality;
            qualifyingCount++;
        }

        if (denominator < double.Epsilon || qualifyingCount < minRevisions) return null;

        double composite = numerator / denominator;
        return Math.Clamp((composite + 0.30) / 0.60, 0.0, 1.0);
    }

    /// <summary>
    /// OLS slope of EPS surprise percentages over the last 6 reported quarters (oldest → newest).
    /// Positive = analyst estimates are being beaten by an increasing margin — estimate reset
    /// cycle in progress. Returns null when fewer than 3 reported quarters are available.
    /// </summary>
    private static double? ComputeEpsSurpriseAcceleration(IReadOnlyList<TipRanksEarningsRecord> records)
    {
        var surprises = records
            .Where(r => r.EpsSurprisePercent.HasValue)
            .OrderBy(r => r.FiscalYear).ThenBy(r => r.FiscalQuarter)
            .TakeLast(6)
            .Select(r => r.EpsSurprisePercent!.Value)
            .ToList();

        return surprises.Count >= 3 ? OlsSlope(surprises) : null;
    }

    /// <summary>
    /// OLS slope of revenue surprise percentages over the last 6 reported quarters.
    /// Same interpretation as <see cref="ComputeEpsSurpriseAcceleration"/>.
    /// </summary>
    private static double? ComputeRevenueSurpriseAcceleration(IReadOnlyList<TipRanksEarningsRecord> records)
    {
        var surprises = records
            .Where(r => r.RevenueSurprisePercent.HasValue)
            .OrderBy(r => r.FiscalYear).ThenBy(r => r.FiscalQuarter)
            .TakeLast(6)
            .Select(r => r.RevenueSurprisePercent!.Value)
            .ToList();

        return surprises.Count >= 3 ? OlsSlope(surprises) : null;
    }

    /// <summary>
    /// OLS slope of year-over-year EPS growth rates across the last 4 reported quarters.
    /// Positive = earnings growth is accelerating (O'Neil "A" criterion).
    /// Requires same-quarter data from the prior year for each recent quarter.
    /// Returns null when fewer than 3 YoY comparisons can be computed.
    /// </summary>
    internal static double? ComputeEpsGrowthAcceleration(IReadOnlyList<TipRanksEarningsRecord> records)
    {
        var byKey = records.ToDictionary(r => (r.FiscalYear, r.FiscalQuarter));
        var growthRates = new List<double>();

        foreach (var r in records
            .Where(r => r.EpsActual.HasValue)
            .OrderByDescending(r => r.FiscalYear).ThenByDescending(r => r.FiscalQuarter)
            .Take(4))
        {
            if (!byKey.TryGetValue((r.FiscalYear - 1, r.FiscalQuarter), out var prev)) continue;
            if (prev.EpsActual is null || prev.EpsActual == 0) continue;
            growthRates.Add((r.EpsActual!.Value - prev.EpsActual.Value) / Math.Abs(prev.EpsActual.Value));
        }

        growthRates.Reverse(); // oldest first for slope
        return growthRates.Count >= 3 ? OlsSlope(growthRates) : null;
    }

    /// <summary>
    /// Buy-ratio delta between the most-recent 4 consensus snapshots and the oldest 4 in the
    /// 90-120 day window loaded into <c>ConsensusHistory</c>.
    /// Positive delta = consensus is strengthening; negative = analysts are downgrading.
    /// Returns null when fewer than 5 snapshots are available (can't distinguish trend from noise).
    /// </summary>
    internal static double? ComputeConsensusDrift(IReadOnlyList<TipRanksConsensusSnapshot> history)
    {
        if (history.Count < 5) return null;

        static double BuyRatio(TipRanksConsensusSnapshot s)
        {
            var total = s.BuyCount + s.HoldCount + s.SellCount;
            return total > 0 ? (double)s.BuyCount / total : 0.5;
        }

        var recent = history.TakeLast(4).Average(BuyRatio);
        var older = history.Take(4).Average(BuyRatio);
        return recent - older;
    }

    /// <summary>SR weight component: <c>(SR + 0.05)^2.5 + 0.1</c>.</summary>
    /// <remarks>SR=0.5 → 0.32 · SR=0.75 → 0.67 · SR=0.9 → 0.98 · SR=1.0 → 1.23</remarks>
    private static double AnalystSuccessRateWeight(double successrate) =>
        CalculationUtilities.GetSigmoidValue(successrate * 100, 0.1, 60);

    /// <summary>AR weight component: <c>(((AR / 2)^0.25 + 0.1) − 0.25) × 2</c>.</summary>
    /// <remarks>
    /// AR=0 → −0.30 (clamped to 0 by caller) · AR=0.1 → 0.65 · AR=0.5 → 1.11 · AR=1.0 → 1.38 · AR=1.5 → 1.56.
    /// Negative AR is treated as 0 before calling.
    /// </remarks>
    private static double AnalystAvgReturnWeight(double averageReturn) =>
        CalculationUtilities.GetSigmoidValue(averageReturn * 100, 0.18, 30);

    /// <summary>
    /// Returns <see langword="true"/> when at least one analyst with a quality score at or above
    /// <paramref name="options"/>.<see cref="StockAnalysisOptions.TopAnalystQualityThreshold"/> has
    /// published a buy-equivalent rating within the configured look-back window.
    /// Buy-equivalent ratings: "strong buy", "buy", "outperform", "overweight".
    /// </summary>
    internal static bool ComputeIsTopAnalystPick(
        IReadOnlyList<TipRanksAnalystRating> ratings,
        StockAnalysisOptions options)
    {
        var cutoff = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-options.TopAnalystPickWindowDays);
        return ratings
            .Any(r =>
                r.Date >= cutoff &&
                ComputeAnalystQualityScore(r.AnalystSuccessRate, r.AnalystAvgReturn) >= options.TopAnalystQualityThreshold &&
                IsTopAnalystBuyRating(r.NewRating));
    }

    private static bool IsTopAnalystBuyRating(string? rating)
    {
        if (rating is null) return false;
        var s = rating.Trim().ToLowerInvariant();
        return s.Contains("strong buy") || s is "buy" or "outperform" or "overweight";
    }

    /// <summary>
    /// Computes an analyst quality score on a 0–100 scale from <paramref name="successRate"/> (SR)
    /// and <paramref name="avgReturn"/> (AR), both stored as fractions (e.g. 0.9 = 90 %, 0.15 = 15 %).
    /// <para>
    /// Delegates to <see cref="AnalystSuccessRateWeight"/> and <see cref="AnalystAvgReturnWeight"/>,
    /// multiplies the two components and normalises to 0–100.
    /// The AR weight is clamped to 0 for non-positive values, so analysts with zero or negative
    /// average returns contribute 0 weight (breakeven ≈ AR 0.1 %).
    /// Theoretical maximum: SR=1.0 × AR=1.5 ≈ 1.230 × 1.560 = 1.920 → score 100.
    /// </para>
    /// </summary>
    internal static double ComputeAnalystQualityScore(double? successRate, double? avgReturn)
    {
        var sr = Math.Clamp(successRate ?? 0.4, 0.0, 1.0);
        var ar = Math.Max(0.0, avgReturn ?? 0.0);

        var srWeight = AnalystSuccessRateWeight(sr);
        var arWeight = Math.Max(0.0, AnalystAvgReturnWeight(ar));

        return Math
            .Round(
                Math
                    .Clamp(
                        srWeight * arWeight / 100.0,
                        0.0,
                        100.0),
                    1);
    }


    /// <summary>
    /// Scores the latest quarter's hedge-fund share change as a fraction of total holdings.
    /// Returns null when SharesChange is unavailable.
    /// </summary>
    /// <summary>
    /// Recency-weighted hedge-fund accumulation score across the available quarterly snapshots.
    /// Each quarter is scored individually via <see cref="ScoringCurves.HedgeFundAccumulation"/>;
    /// weights halve for each older quarter (1.0, 0.5, 0.25, 0.125, …) so the most recent
    /// filing dominates while multi-quarter consistency raises or lowers the final signal.
    /// Returns null when no entry with share-change data is available.
    /// </summary>
    internal static double? ComputeHedgeFundScore(IReadOnlyList<TipRanksHedgeFundActivity> trend)
    {
        double weightedScore = 0.0;
        double totalWeight = 0.0;
        double weight = 1.0;

        foreach (var entry in trend.OrderByDescending(h => h.Date))
        {
            if (entry.SharesChange is not long sharesChange)
            {
                weight *= 0.5;
                continue;
            }

            double fraction = entry.TotalShares is long totalShares && totalShares > 0
                ? (double)sharesChange / totalShares
                : sharesChange > 0 ? 0.05 : sharesChange < 0 ? -0.05 : 0.0;

            weightedScore += weight * ScoringCurves.HedgeFundAccumulation(fraction);
            totalWeight += weight;
            weight *= 0.5;
        }

        return totalWeight > double.Epsilon ? weightedScore / totalWeight : null;
    }

    /// <summary>
    /// Trend-aware options-sentiment score.
    /// <para>
    /// Rather than averaging the full 30-day P/C ratio window (which buries any pre-catalyst
    /// positioning), the score is anchored on the most recent 5 trading sessions.
    /// When at least 10 sessions are available a trend bonus/penalty of up to ±0.15 is applied:
    /// a falling P/C ratio (more calls being bought recently than earlier) is a bullish signal
    /// — smart money frequently positions via calls in the days before a catalyst.
    /// </para>
    /// </summary>
    internal static double? ComputeOptionsSentimentScore(IReadOnlyList<TipRanksOptionsActivity> flow)
    {
        var ratios = flow
            .Where(o => o.PutCallRatio.HasValue)
            .OrderByDescending(o => o.Date)
            .Select(o => o.PutCallRatio!.Value)
            .ToList();

        if (ratios.Count == 0) return null;

        // Anchor on the most recent (up to 5) sessions.
        var recentAvg = ratios.Take(5).Average();
        var baseScore = ScoringCurves.PutCallRatio(recentAvg);

        // Trend bonus: if P/C is declining (calls gaining dominance) add up to +0.15;
        // if rising (put pressure building) subtract up to −0.15.
        if (ratios.Count >= 10)
        {
            var earlierAvg = ratios.Skip(5).Take(10).Average();
            if (earlierAvg > 0)
            {
                // Positive = declining P/C = bullish; negative = rising P/C = bearish.
                var trendFraction = (earlierAvg - recentAvg) / earlierAvg;
                baseScore += Math.Clamp(trendFraction * 0.20, -0.15, 0.15);
            }
        }

        return Math.Clamp(baseScore, 0.0, 1.0);
    }

    /// <summary>
    /// Multiplier applied to a transaction's share count based on TipRanks action-type classification.
    /// Informative trades carry full weight; automatic (tax plan, option exercise) trades are discounted.
    /// Sells are always discounted more than buys: insiders sell for many non-negative reasons.
    /// </summary>
    internal static double ActionTypeWeight(string? actionType, bool isBuy) =>
        actionType?.ToLowerInvariant() switch
        {
            "informativebuy" => 1.00,   // genuine discretionary purchase — maximum bullish signal
            "uninformativebuy" => 0.60,   // 10b5-1 / automatic — still positive, but plan-driven
            "informativesell" => 1.00,   // genuine discretionary sale — full bearish weight
            "uninformativesell" => 0.30,   // automatic / tax plan — minimal bearish weight
            _ when isBuy => 0.80,   // unclassified buy — modest discount
            _ => 0.65,   // unclassified sell — larger discount (most sells are benign)
        };

    /// <summary>True when the most recent quarterly hedge-fund snapshot shows net share accumulation.</summary>
    private static bool IsHedgeFundAccumulating(IReadOnlyList<TipRanksHedgeFundActivity> trend)
        => trend.OrderByDescending(h => h.Date).FirstOrDefault()?.SharesChange > 0;

    /// <summary>
    /// Computes SVR5 (5-day average ShortVolumeRatio) and SVR20 (20-day average) from the
    /// most-recent-first list loaded from <c>FinraShortVolumeDaily</c>.
    /// Returns (null, null) when fewer than 5 records are available.
    /// </summary>
    internal static (double? Svr5, double? Svr20) ComputeSvrAverages(
        IReadOnlyList<Data.Abstractions.Entities.FinraShortVolumeDaily> records)
    {
        if (records.Count < 5) return (null, null);

        var svr5 = records.Take(5).Average(r => (double)r.ShortVolumeRatio);
        var svr20 = records.Count >= 20
            ? records.Take(20).Average(r => (double)r.ShortVolumeRatio)
            : records.Average(r => (double)r.ShortVolumeRatio);

        return (svr5, svr20);
    }

    // ── Short Pressure dimension ─────────────────────────────────────────────────
    // Aggregates all short-side signals into one inverted scored dimension.
    // High score = low short pressure (bullish); low score = heavy short overhang (bearish).
    //
    // Sources: ShortInterestLevel (0.40) — absolute SI % of float.
    //          ShortVolumeTrend  (0.30) — FINRA SVR5-SVR20; negative = covering = bullish.
    //          ShortInterestTrend(0.20) — SI delta between TipRanks snapshots.
    //          DaysToCover       (0.10) — FINRA days-to-cover; low = easy exit.

    internal static ScoreDimension? ComputeShortPressureDimension(
        decimal? shortInterestPercent,
        decimal? previousShortInterestPercent,
        decimal? finraChangePercent,
        decimal? finraDaysToCover,
        double? svrTrend,
        double? svr5,
        StockAnalysisOptions options)
    {
        // SI % of float is the preferred source; TipRanks does not publish this value so it is
        // always null today.  Fall back to the 5-day short volume ratio (SVR5) as a directional
        // proxy: high short-volume fraction = heavy short-side activity = similar bearish signal.
        double? siLevel = shortInterestPercent.HasValue
            ? ScoringCurves.ShortInterestLevel((double)shortInterestPercent.Value)
            : svr5.HasValue ? ScoringCurves.ShortVolumeLevelFromSvr(svr5.Value) : null;

        double? svrScore = svrTrend.HasValue ? ScoringCurves.ShortVolumeTrend(svrTrend.Value) : null;

        double? siTrend = null;
        if (shortInterestPercent.HasValue && previousShortInterestPercent.HasValue)
            siTrend = ScoringCurves.ShortInterestTrend((double)(shortInterestPercent.Value - previousShortInterestPercent.Value));
        else if (finraChangePercent.HasValue)
            siTrend = ScoringCurves.ShortInterestTrend((double)finraChangePercent.Value / 100.0);

        double? dtcScore = finraDaysToCover.HasValue
            ? ScoringCurves.DaysToCover((double)finraDaysToCover.Value)
            : null;

        ScoreDimension[] leaves =
        [
            Leaf("ShortInterestLevel", "Short interest as % of float (primary) or 5-day short volume ratio SVR5 (proxy when SI % is unavailable) - inverted; low short activity = high score",
                 0, siLevel,  0.40),
            Leaf("ShortVolumeTrend",   "FINRA SVR5-SVR20: negative = shorts covering (bullish), positive = piling in (bearish)",
                 1, svrScore, 0.30),
            Leaf("ShortInterestTrend", "Change in SI % between two TipRanks snapshots — falling SI = improving score",
                 2, siTrend,  0.20),
            Leaf("DaysToCover",        "FINRA days-to-cover: low DTC = easy exit = less overhang",
                 3, dtcScore, 0.10),
        ];

        var score = WeightedDimensionScore(leaves);
        return score.HasValue
            ? new ScoreDimension("ShortPressure", "Short Pressure",
                "Inverted short-side composite: SI level (40 %), FINRA short-volume trend SVR5-SVR20 (30 %), SI change trend (20 %), days-to-cover (10 %). Higher score = less short pressure = bullish.",
                8, score, options.ShortPressureWeight, leaves)
            : null;
    }
    // ── Execution dimension ───────────────────────────────────────────────────────
    // Excluded from OverallScore (weight=0) — informational signal used for
    // investment profile classification.
    //
    // Sources: EPS beat streak (0.40), PT revision velocity (0.30),
    //          hedge-fund accumulation (0.15), options flow sentiment (0.15).

    private static ScoreDimension? ComputeExecutionDimension(
        int? epsBeatStreak,
        int? revenueBeatStreak,
        double? ptRevisionScore,
        double? ptRevisionBurst,
        double? hedgeFundScore,
        double? optionsSentimentScore,
        double epsDispersionMultiplier,
        double? epsSurpriseAcceleration,
        double? revenueSurpriseAcceleration,
        StockAnalysisOptions options)
    {
        // EPS dispersion multiplier [0.6, 1.2]: tight analyst estimates boost the beat streak;
        // high estimate variance signals an unreliable consensus and reduces confidence.
        double? beatLeaf = epsBeatStreak.HasValue
            ? Math.Clamp(ScoringCurves.EpsBeatStreak(epsBeatStreak.Value) * epsDispersionMultiplier, 0.0, 1.0)
            : null;
        double? revLeaf = revenueBeatStreak.HasValue ? ScoringCurves.EpsBeatStreak(revenueBeatStreak.Value) : null;
        double? ptLeaf = ptRevisionScore.HasValue ? ScoringCurves.PtRevisionVelocity(ptRevisionScore.Value) : null;
        double? burstLeaf = ptRevisionBurst.HasValue ? ScoringCurves.PtRevisionVelocity(ptRevisionBurst.Value) : null;
        double? surpriseAccelLeaf = epsSurpriseAcceleration.HasValue ? ScoringCurves.SurpriseAcceleration(epsSurpriseAcceleration.Value) : null;
        double? revSurpriseAccelLeaf = revenueSurpriseAcceleration.HasValue ? ScoringCurves.SurpriseAcceleration(revenueSurpriseAcceleration.Value) : null;

        ScoreDimension[] leaves =
        [
            Leaf("EpsBeatStreak",          "Consecutive quarters beating EPS estimates (0→0, 1→35, 2→60, 3→80, 4→95, 5+→100)",
                 0, beatLeaf,               0.25),
            Leaf("RevenueBeatStreak",      "Consecutive quarters beating revenue estimates (same scoring curve as EPS beat streak)",
                 1, revLeaf,               0.10),
            Leaf("RevenueSurpriseAccel",   "OLS slope of revenue surprise % over last 6 quarters — accelerating beats signal a revenue estimate reset cycle",
                 2, revSurpriseAccelLeaf,  0.05),
            Leaf("PtRevisionVelocity",     "Quality-weighted average PT revision magnitude and direction over the last 90 days (0 = consensus cuts, 0.5 = neutral, 1 = strong consensus raises)",
                 3, ptLeaf,               0.18),
            Leaf("PtRevisionBurst",        "Same quality-weighted formula over a 14-day post-earnings window — rapid analyst consensus shifts after beats are the highest-conviction PT revision signal (requires ≥2 revisions)",
                 4, burstLeaf,            0.15),
            Leaf("EpsSurpriseAcceleration","OLS slope of EPS surprise % over last 6 quarters — positive slope signals analyst estimate reset in progress (the most reliable predictor of near-term outperformance)",
                 5, surpriseAccelLeaf,    0.15),
            Leaf("HedgeFundAccumulation",  "Recency-weighted trend across recent quarterly 13F snapshots (latest quarter carries full weight; each older quarter halves)",
                 6, hedgeFundScore,        0.08),
            Leaf("OptionsSentiment",       "Average put/call ratio over recent trading days (lower = more bullish call positioning)",
                 7, optionsSentimentScore, 0.04),
        ];

        var score = WeightedDimensionScore(leaves);
        return score.HasValue
            ? new ScoreDimension("Execution", "Execution",
                "Smart-money and execution composite: EPS beat streak (25 %), revenue beat streak (10 %), revenue surprise acceleration (5 %), PT revision velocity 90d (18 %), PT revision burst 14d (15 %), EPS surprise acceleration (15 %), hedge-fund accumulation (8 %), options flow (4 %). Excluded from Overall — used for investment profile classification.",
                9, score, options.ExecutionWeight, leaves)
            : null;
    }

    // ── Investment profile classification ─────────────────────────────────────────
    // Three independent horizon profiles; a stock may qualify for multiple.
    // Diamond = QuickWin with LongTerm or MediumTerm backing.

    private static InvestmentProfile ClassifyInvestmentProfile(
        ScoreDimension? analystConviction,
        ScoreDimension? momentum,
        ScoreDimension? fundamental,
        ScoreDimension? growth,
        ScoreDimension? sentiment,
        ScoreDimension? insiderActivity,
        ScoreDimension? overall,
        ScoreDimension? shortPressure,
        int? epsBeatStreak,
        bool hedgeFundAccumulating,
        int? daysUntilEarnings,
        TipRanksRating? tipRanks,
        double? rsRating,
        decimal? finraDaysToCover,
        double? svrTrend,
        double? svrAcceleration,
        StockAnalysisOptions options)
    {
        // ── Long-term ("Buy and forget") ──────────────────────────────────────────
        // Strong fundamentals + consistent execution + analyst conviction + SmartScore anchor.
        var longTerm =
            fundamental?.Score >= options.LongTermMinFundamentalScore &&
            growth?.Score >= options.LongTermMinGrowthScore &&
            analystConviction?.Score >= options.LongTermMinConvictionScore &&
            tipRanks?.SmartScore >= options.LongTermMinSmartScore &&
            (!epsBeatStreak.HasValue || epsBeatStreak.Value >= options.LongTermMinEpsBeatStreak);

        // ── Medium-term ("6 months to 3 years") ──────────────────────────────────
        // Catalyst building: solid overall score + analyst upside + smart money entering.
        var mediumTerm =
            overall?.Score >= options.MediumTermMinOverallScore &&
            analystConviction?.Score >= options.MediumTermMinConvictionScore &&
            growth?.Score >= options.MediumTermMinGrowthScore &&
            tipRanks?.AnalystUpsidePercent >= options.MediumTermMinAnalystUpside &&
            (insiderActivity?.Score >= options.MediumTermMinInsiderScore || hedgeFundAccumulating);

        // ── Quick Win ("beat the market in 3 months") ────────────────────────────
        // Technical breakout confirmed by top-quartile RS, analyst backing and crowd
        // sentiment.  Earnings risk is only a blocker for stocks without a proven beat
        // track record — consistent beaters (streak ≥ EarningsRiskMinBeatStreak) are NOT
        // blocked: for them the pre-earnings window IS the momentum setup.
        var isProvenBeater = epsBeatStreak >= options.EarningsRiskMinBeatStreak;
        var inEarningsRisk = daysUntilEarnings is int due && due <= options.EarningsRiskWindowDays && !isProvenBeater;
        var quickWin =
            !inEarningsRisk &&
            momentum?.Score >= options.QuickWinMinMomentumScore &&
            rsRating >= options.QuickWinMinRsRating &&
            analystConviction?.Score >= options.QuickWinMinConvictionScore &&
            sentiment?.Score >= options.QuickWinMinSentimentScore;

        return new InvestmentProfile
        {
            IsLongTermBuy = longTerm,
            IsMediumTermBuy = mediumTerm,
            IsQuickWin = quickWin,
            HedgeFundAccumulating = hedgeFundAccumulating,
            IsSqueezeSetup = shortPressure?.Score <= options.SqueezeSetupMaxShortPressureScore
                && overall?.Score >= options.SqueezeSetupMinOverallScore
                && momentum?.Score >= options.SqueezeSetupMinMomentumScore,
            IsExitSignal = !longTerm && !mediumTerm && !quickWin && ComputeExitSignal(overall, momentum, analystConviction, options),
            ExitReason = !longTerm && !mediumTerm && !quickWin ? BuildExitReason(overall, momentum, analystConviction, options) : null,
        };
    }

    private static bool ComputeExitSignal(
        ScoreDimension? overall,
        ScoreDimension? momentum,
        ScoreDimension? analystConviction,
        StockAnalysisOptions options)
    {
        if (overall?.Score <= options.ExitSignalCollapseScore) return true;
        return momentum?.Score <= options.ExitSignalMaxMomentumScore
            && analystConviction?.Score <= options.ExitSignalMaxConvictionScore;
    }

    private static string? BuildExitReason(
        ScoreDimension? overall,
        ScoreDimension? momentum,
        ScoreDimension? analystConviction,
        StockAnalysisOptions options)
    {
        if (overall?.Score <= options.ExitSignalCollapseScore)
            return $"Overall score has collapsed to {overall.Score:F0}/100 — the investment thesis is broken. Consider exiting.";

        if (momentum?.Score <= options.ExitSignalMaxMomentumScore
            && analystConviction?.Score <= options.ExitSignalMaxConvictionScore)
            return $"Price momentum has broken down ({momentum?.Score:F0}/100) and analyst conviction is weak ({analystConviction?.Score:F0}/100). Consider trimming or exiting.";

        return null;
    }

    // ── Insider Activity ──────────────────────────────────────────────────────────
    // Sources:
    //   • Share-weighted net buyer ratio (0.40) — preferred; falls back to count-based.
    //   • Cluster signal (0.35)               — distinct buyers = independent conviction.
    //   • Size-vs-market-cap signal (0.25)     — net buy value / market cap; most volatile.
    //
    // Key design decisions:
    //   • When transaction-level data is available, the ratio is computed from total
    //     shares bought vs sold (share-weighted), not raw transaction counts.
    //     One executive buying 500 000 shares outweighs ten buying 1 000 each.
    //   • SizeSignal normalises net buy value by market cap so large-cap companies'
    //     insider activity is judged on the same scale as small-caps.
    //     It is the most volatile leaf: each new filing shifts it immediately.
    //   • Sells are penalised less: insiders sell for liquidity/tax reasons;
    //     buys are almost always discretionary positive signals.
    //   • Coverage is discounted via sqrt(total / InsiderCoverageReference) so
    //     thin data (1–2 transactions) stays close to the neutral 50 rather than
    //     swinging the score on a single event.

    internal static ScoreDimension? ComputeInsiderActivityDimension(
        TipRanksRating? t,
        IReadOnlyList<Data.Abstractions.Entities.TipRanksInsiderTransaction> transactions,
        Data.Abstractions.Entities.StockPrice? latestPrice,
        StockAnalysisOptions options)
    {
        // ── Net-buyer ratio ──────────────────────────────────────────────────────
        // Prefer share-weighted ratio from individual transactions when available;
        // fall back to count-based aggregates from TipRanksRating.
        double netScore;
        int totalTransactions;
        int distinctBuyers;

        double? recencyScore = null;

        if (transactions.Count > 0)
        {
            // Action-type weighting: informative trades carry full weight; automatic / tax-driven
            // trades are discounted so a routine option-exercise or 10b5-1 plan sale does not
            // overwhelm the signal from a discretionary purchase.
            double effectiveBuyShares = transactions
                .Where(x => string.Equals(x.TransactionType, "Buy", StringComparison.OrdinalIgnoreCase))
                .Sum(x => (x.SharesAmount ?? 0L) * ActionTypeWeight(x.ActionType, isBuy: true));
            double effectiveSellShares = transactions
                .Where(x => string.Equals(x.TransactionType, "Sell", StringComparison.OrdinalIgnoreCase))
                .Sum(x => (x.SharesAmount ?? 0L) * ActionTypeWeight(x.ActionType, isBuy: false));
            totalTransactions = transactions.Count;
            distinctBuyers = transactions.Where(x => string.Equals(x.TransactionType, "Buy", StringComparison.OrdinalIgnoreCase))
                                            .Select(x => x.InsiderName).Distinct().Count(n => n is not null);

            if (effectiveBuyShares == 0.0 && effectiveSellShares == 0.0) return null;

            // Log-ratio on action-weighted share volumes, coverage-scaled exactly as the count-based formula.
            var logRatio = Math.Log((effectiveBuyShares + 1.0) / (effectiveSellShares + 1.0));
            const double insiderLogNorm = 20.0; // wider norm because share counts are large numbers
            var coverage = Math.Min(1.0, Math.Sqrt((double)totalTransactions / options.InsiderCoverageReference));
            netScore = Math.Max(0.0, Math.Min(1.0, 0.5 + (logRatio / insiderLogNorm) * coverage));

            // ── Recency-weighted flow ratio ──────────────────────────────────────────
            // Insider intent decays with time: purchases last week are far more actionable
            // than a block bought 11 weeks ago.  Each transaction is weighted by
            // exp(−daysOld / 45) giving a ~6-week halflife.
            // Score = recencyBuys / (recencyBuys + recencySells) on the same action-type weights.
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            const double halflifeDays = 45.0;
            double recencyBuys = transactions
                .Where(x => string.Equals(x.TransactionType, "Buy", StringComparison.OrdinalIgnoreCase))
                .Sum(x =>
                {
                    var daysOld = Math.Max(0, today.DayNumber - x.Date.DayNumber);
                    return (x.SharesAmount ?? 0L)
                           * Math.Exp(-daysOld / halflifeDays)
                           * ActionTypeWeight(x.ActionType, isBuy: true);
                });
            double recencySells = transactions
                .Where(x => string.Equals(x.TransactionType, "Sell", StringComparison.OrdinalIgnoreCase))
                .Sum(x =>
                {
                    var daysOld = Math.Max(0, today.DayNumber - x.Date.DayNumber);
                    return (x.SharesAmount ?? 0L)
                           * Math.Exp(-daysOld / halflifeDays)
                           * ActionTypeWeight(x.ActionType, isBuy: false);
                });
            var recencyTotal = recencyBuys + recencySells;
            if (recencyTotal > 0)
                recencyScore = recencyBuys / recencyTotal;
        }
        else
        {
            // Fallback: count-based (original formula — no regression when transactions absent).
            if (t?.InsiderBuyCount3M is null && t?.InsiderSellCount3M is null) return null;
            var buys = t!.InsiderBuyCount3M ?? 0;
            var sells = t!.InsiderSellCount3M ?? 0;
            totalTransactions = buys + sells;
            distinctBuyers = t!.InsiderBuyersCount3M ?? 0;

            if (totalTransactions == 0) return null;

            var logRatio = Math.Log((distinctBuyers + 1.0) / ((t!.InsiderSellersCount3M ?? 0) + 1.0));
            const double insiderLogNorm = 4.0;
            var coverage = Math.Min(1.0, Math.Sqrt((double)totalTransactions / options.InsiderCoverageReference));
            netScore = Math.Max(0.0, Math.Min(1.0, 0.5 + (logRatio / insiderLogNorm) * coverage));
            // recencyScore stays null — no transaction dates available in the fallback path.
        }

        // ── Cluster signal ───────────────────────────────────────────────────────
        // Continuous ramp: requires 5 distinct insiders for full score.
        // A single buyer driving many transactions no longer saturates the signal;
        // genuine cluster conviction (multiple independent decision-makers) is rewarded.
        double? clusterScore = distinctBuyers > 0
            ? Math.Min(1.0, distinctBuyers / 5.0)
            : (double?)null;

        // ── Size-vs-market-cap signal ────────────────────────────────────────────
        // Net buy value as a fraction of market cap — most volatile and most informative.
        // Null when transaction data or market cap is unavailable.
        double? sizeScore = null;
        if (transactions.Count > 0 && t?.MarketCap is > 0 && latestPrice?.Close is > 0
            && transactions.Any(x => x.SharesAmount > 0))
        {
            var netShares = transactions
                .Sum(x => string.Equals(x.TransactionType, "Buy", StringComparison.OrdinalIgnoreCase) ? (x.SharesAmount ?? 0L) : -(x.SharesAmount ?? 0L));
            var netValue = (double)netShares * (double)latestPrice!.Close;
            var fraction = netValue / (double)t!.MarketCap!.Value;
            sizeScore = ScoringCurves.InsiderSizeSignal(fraction);
        }

        ScoreDimension[] leaves =
        [
            Leaf("RecencyFlow",       "Recency-weighted share flow (45d halflife): recent buy pressure relative to total activity; null in fallback path",
                 0, recencyScore,    0.30),
            Leaf("NetBuyerRatio",     "Share-weighted log-ratio of insider buyers vs sellers, coverage-scaled; neutral 50 when balanced",
                 1, netScore,        0.30),
            Leaf("ClusterSignal",     "Continuous cluster depth: 5 distinct insiders = 1.0; scales linearly — 1 buyer → 0.20, 3 → 0.60, 5+ → 1.0",
                 2, clusterScore,    0.25),
            Leaf("InsiderSizeSignal", "Net buy value as fraction of market cap — updates on each new SEC filing",
                 3, sizeScore,       0.15),
        ];

        var score = WeightedDimensionScore(leaves);
        return score.HasValue
            ? new ScoreDimension("InsiderActivity", "Insider Activity",
                "Recency-weighted flow (30 %), share-weighted net buyer ratio (30 %), continuous cluster depth (25 %), size vs market-cap (15 %). " +
                "Recent buying matters more; cluster requires 5 distinct insiders for max score. Short pressure captured separately.",
                7, score, options.InsiderActivityWeight, leaves)
            : null;
    }

    // ── Expected Price ────────────────────────────────────────────────────────────
    // Each provider's average is bell-curve blended with its own High/Low endpoints
    // (70 % centre, 15 % each tail) to reduce the pull of extreme individual estimates.

    private static (decimal? ExpectedPrice, decimal? RawPriceTarget, int AnalystCount) ComputeExpectedPrice(
        StockAnalysisData data, StockAnalysisOptions options)
    {
        var t = data.LatestTipRanks;
        var cap = options.AnalystCoverageReference;
        var currentPrice = data.LatestPrice?.Close ?? data.LatestZacks?.Last;

        // TipRanks buy+hold+sell is the most reliable live analyst count
        var tipAnalystCount = t is null ? 0
            : (t.AnalystBuyCount ?? 0) + (t.AnalystHoldCount ?? 0) + (t.AnalystSellCount ?? 0);

        // Adjusted entries (bell-curve blend) and raw numerator/denominator are built in one pass.
        var entries = new List<(double Target, int Weight)>();
        var rawNumerator = 0.0;
        var rawDenominator = 0;

        // TipRanks: single consensus average — no High/Low available
        if (t?.AnalystPriceTarget is decimal tp)
        {
            var w = Math.Max(1, Math.Min(tipAnalystCount, cap));
            entries.Add(((double)tp, w));
            rawNumerator += (double)tp * w;
            rawDenominator += w;
        }

        if (entries.Count == 0) return (null, null, 0);

        decimal? rawPriceTarget = rawDenominator > 0
            ? Math.Round((decimal)(rawNumerator / rawDenominator), 2)
            : null;

        var totalWeight = entries.Sum(e => e.Weight);
        var weightedAvg = entries.Sum(e => e.Target * e.Weight) / totalWeight;

        // Coverage discount: shift target toward current price when analyst count is thin.
        var coverageBase = tipAnalystCount > 0 ? tipAnalystCount : totalWeight;
        var analystCount = tipAnalystCount > 0 ? tipAnalystCount : totalWeight;

        if (currentPrice is decimal cp && cp > 0)
        {
            var coverage = Math.Min(1.0, Math.Sqrt(coverageBase / (double)options.AnalystCoverageReference));
            var adjusted = (double)cp + (weightedAvg - (double)cp) * coverage;
            return (Math.Round((decimal)adjusted, 2), rawPriceTarget, analystCount);
        }

        return (Math.Round((decimal)weightedAvg, 2), rawPriceTarget, analystCount);
    }

    // ── Overall ───────────────────────────────────────────────────────────────────
    // Weighted composite of the 7 scored dimensions (Income excluded).

    // ── Profile scores ─────────────────────────────────────────────────────────────
    // Three investment-profile composites derived from existing dimension scores.
    // Each weight vector is re-normalised when inputs are null so coverage gaps never
    // produce artificially low readings — same guarantee as WeightedDimensionScore.
    //
    //   Compounder  : quality + growth story for long-term holders
    //   Catalyst    : analyst + growth + momentum + execution for medium-term plays
    //   Momentum    : price trend + conviction + sentiment + execution for quick wins

    private static (double? Compounder, double? Catalyst, double? MomentumProfile) ComputeProfileScores(
        ScoreDimension? conviction,
        ScoreDimension? momentum,
        ScoreDimension? fundamental,
        ScoreDimension? growth,
        ScoreDimension? sentiment,
        ScoreDimension? execution) => (
            // Compounder: quality + growth story for long-term holders.
            // aiInsight removed; its 0.15 weight redistributed to fundamental (+0.10) and execution (+0.05).
            ProfileScore((fundamental?.Score, 0.35), (growth?.Score, 0.25), (conviction?.Score, 0.20),
                         (execution?.Score, 0.15), (sentiment?.Score, 0.05)),
            // Catalyst: analyst + growth + momentum + execution for medium-term plays.
            ProfileScore((conviction?.Score, 0.30), (growth?.Score, 0.25), (momentum?.Score, 0.20),
                         (execution?.Score, 0.15), (sentiment?.Score, 0.10)),
            // Momentum profile: price trend + conviction + sentiment + execution for quick wins.
            ProfileScore((momentum?.Score, 0.40), (conviction?.Score, 0.25),
                         (sentiment?.Score, 0.20), (execution?.Score, 0.15)));

    /// <summary>
    /// Weighted average of score/weight pairs with the same convex coverage penalty as
    /// <see cref="WeightedDimensionScore"/>: <c>1 − (missingFraction)^1.5</c>.
    /// Returns null when all inputs are null.
    /// </summary>
    private static double? ProfileScore(params (double? Score, double Weight)[] inputs)
    {
        var totalWeight = 0.0;
        var coveredWeight = 0.0;
        var weightedSum = 0.0;

        foreach (var (score, weight) in inputs)
        {
            totalWeight += weight;
            if (score.HasValue)
            {
                coveredWeight += weight;
                weightedSum += weight * score.Value;
            }
        }

        if (coveredWeight < double.Epsilon) return null;
        var missingFraction = (totalWeight - coveredWeight) / totalWeight;
        return Math.Round(weightedSum / coveredWeight * (1.0 - Math.Pow(missingFraction, 1.5)), 1);
    }

    private static ScoreDimension? ComputeOverallDimension(
        ScoreDimension? analystConviction,
        ScoreDimension? momentum,
        ScoreDimension? fundamental,
        ScoreDimension? growth,
        ScoreDimension? sentiment,
        ScoreDimension? insiderActivity,
        ScoreDimension? execution,
        ScoreDimension? shortPressure,
        StockAnalysisOptions options)
    {
        // Proxy leaf nodes carry each dimension's 0–100 score and configured weight.
        // GeometricMeanDimensionScore penalises imbalance: a broken dimension cannot be
        // hidden by strength elsewhere. Coverage penalty applied when dimensions are null.
        ScoreDimension[] contributors =
        [
            new("Momentum",          "Momentum",        "", 0, momentum?.Score,          options.MomentumWeight,          []),
            new("Growth",            "Growth",           "", 1, growth?.Score,             options.GrowthWeight,            []),
            new("AnalystConviction", "Conviction",       "", 2, analystConviction?.Score, options.AnalystConvictionWeight, []),
            new("Fundamental",       "Fundamental",      "", 3, fundamental?.Score,        options.FundamentalWeight,       []),
            new("Execution",         "Execution",        "", 4, execution?.Score,          options.ExecutionWeight,         []),
            new("Sentiment",         "Sentiment",        "", 5, sentiment?.Score,          options.SentimentWeight,         []),
            new("ShortPressure",     "Short Pressure",   "", 6, shortPressure?.Score,      options.ShortPressureWeight,     []),
            new("InsiderActivity",   "Insider Activity", "", 7, insiderActivity?.Score,    options.InsiderActivityWeight,   []),
        ];

        var rawScore = GeometricMeanDimensionScore(contributors);
        var score = rawScore.HasValue ? (double?)StretchOverallScore(rawScore.Value) : null;
        return score.HasValue
            ? new ScoreDimension(
                "Overall",
                "Overall",
                "Weighted geometric mean of 8 dimensions: Momentum (23 %), Growth (21 %), Conviction (17 %), " +
                "Fundamental (14 %), Execution (10 %), Sentiment (6 %), Short Pressure (5 %), Insider Activity (4 %). " +
                "Any broken dimension drags the composite down more aggressively than a plain weighted average.",
                0, score, 0, [])
            : null;
    }

    /// <summary>
    /// Gently stretches the raw geometric-mean overall score to spread the distribution upward.
    /// Scores at or below 50 are unaffected (weak stocks stay weak).
    /// Each point above 50 is amplified by a factor of 1.20, capped at 100.
    /// <para>
    /// Effect: raw 65 → 68, raw 70 → 74, raw 75 → 80, raw 80 → 86.
    /// The current real-world maximum (~76) maps to ~81; exceptional stocks enter the 85+ range.
    /// </para>
    /// </summary>
    private static double StretchOverallScore(double raw) =>
        raw <= 50.0
            ? raw
            : Math.Min(100.0, 50.0 + (raw - 50.0) * 1.20);

    // ── Core helpers ──────────────────────────────────────────────────────────────

    /// <summary>Creates a leaf <see cref="ScoreDimension"/> with Score on the 0–100 scale.</summary>
    internal static ScoreDimension Leaf(string name, string description, int order, double? value01, double weight) =>
        new(name, ScoringCurves.LeafLabels.GetValueOrDefault(name, name), description, order,
            value01.HasValue ? Math.Round(value01.Value * 100.0, 1) : (double?)null,
            weight, []);

    /// <summary>
    /// Computes a weighted average of <see cref="ScoreDimension"/> nodes (0–100 scale),
    /// applying a non-linear coverage penalty: <c>1 − (missingFraction)^1.5</c>.
    /// Returns null when no node has a value.
    /// </summary>
    internal static double? WeightedDimensionScore(IReadOnlyList<ScoreDimension> nodes)
    {
        var totalDeclaredWeight = 0.0;
        var coveredWeight = 0.0;
        var weightedSum = 0.0;

        foreach (var node in nodes)
        {
            totalDeclaredWeight += node.Weight;
            if (node.Score.HasValue)
            {
                coveredWeight += node.Weight;
                weightedSum += node.Weight * node.Score.Value;
            }
        }

        if (coveredWeight < double.Epsilon) return null;

        var missingFraction = (totalDeclaredWeight - coveredWeight) / totalDeclaredWeight;
        var normalizedScore = weightedSum / coveredWeight;
        var coverageMultiplier = 1.0 - Math.Pow(missingFraction, 1.5);
        return Math.Round(normalizedScore * coverageMultiplier, 1);
    }

    /// <summary>
    /// Computes a weighted geometric mean of <see cref="ScoreDimension"/> nodes (0–100 scale).
    /// Unlike the arithmetic mean, the geometric mean penalises imbalance: a single weak
    /// dimension cannot be hidden by strong scores elsewhere.
    /// Applies the same non-linear coverage penalty as <see cref="WeightedDimensionScore"/>:
    /// <c>1 − (missingFraction)^1.5</c>.
    /// Scores below 1.0 are clamped to 1.0 before log-transformation to avoid <c>ln(0)</c>.
    /// Returns <see langword="null"/> when no node has a value.
    /// </summary>
    internal static double? GeometricMeanDimensionScore(IReadOnlyList<ScoreDimension> nodes)
    {
        var totalDeclaredWeight = 0.0;
        var coveredWeight = 0.0;
        var weightedLogSum = 0.0;

        foreach (var node in nodes)
        {
            totalDeclaredWeight += node.Weight;
            if (node.Score.HasValue)
            {
                coveredWeight += node.Weight;
                // Clamp to 1.0: a genuine near-zero score still drags the mean well below any
                // real signal. ln(0) = −∞ would be numerically meaningless.
                weightedLogSum += node.Weight * Math.Log(Math.Max(1.0, node.Score.Value));
            }
        }

        if (coveredWeight < double.Epsilon) return null;

        var missingFraction = (totalDeclaredWeight - coveredWeight) / totalDeclaredWeight;
        var geometricMean = Math.Exp(weightedLogSum / coveredWeight);
        var coverageMultiplier = 1.0 - Math.Pow(missingFraction, 2.0);
        return Math.Round(geometricMean * coverageMultiplier, 1);
    }

    // ── Stock insights ────────────────────────────────────────────────────────────

    /// <summary>
    /// Produces a pre-evaluated list of strength and warning insights for a stock so
    /// the frontend binds directly to <c>stock.stockInsights</c> with no threshold logic.
    /// Strengths mirror the dashboard's green bullets; warnings extend <see cref="SellAnalysis"/>
    /// conditions with broader risk signals.
    /// </summary>
    internal static IReadOnlyList<StockInsightItem> ComputeInsights(
        IReadOnlyList<ScoreDimension> dimensions,
        StockAnalysisMeta meta,
        double? shortInterestPercent,
        SellAnalysis? sellAnalysis)
    {
        var items = new List<StockInsightItem>(16);
        var context = InsightContext.Create(dimensions, meta);

        AddFoundationInsights(context, items);
        AddOpportunityInsights(context, items);
        AddRiskInsights(context, shortInterestPercent, sellAnalysis, items);

        return items;
    }

    private readonly record struct InsightContext(
        double? Profitability, double? BalanceSheet, double? CompoundGrowth,
        double? CapitalEfficiency, double? Valuation,
        double? PriceMomentum, double? EarningsCatalyst, double? SmartMoney, double? Breakout,
        double? LegacyFundamental, double? LegacyGrowth, double? LegacyMomentum,
        double? LegacyConviction, double? LegacyInsider,
        double Upside, double? RsRating, int EpsBeatStreak, int RevenueBeatStreak)
    {
        internal static InsightContext Create(IReadOnlyList<ScoreDimension> dimensions, StockAnalysisMeta meta)
        {
            double? Score(string name) => dimensions.FirstOrDefault(d => d.Name == name)?.Score;

            return new InsightContext(
                Profitability: Score("ProfitabilityPower"),
                BalanceSheet: Score("BalanceSheetFortress"),
                CompoundGrowth: Score("CompoundingGrowth"),
                CapitalEfficiency: Score("CapitalEfficiency"),
                Valuation: Score("ValuationFloor"),
                PriceMomentum: Score("PriceMomentum"),
                EarningsCatalyst: Score("EarningsCatalyst"),
                SmartMoney: Score("SmartMoneyFlow"),
                Breakout: Score("BreakoutSignals"),
                LegacyFundamental: Score("Fundamental"),
                LegacyGrowth: Score("Growth"),
                LegacyMomentum: Score("Momentum"),
                LegacyConviction: Score("AnalystConviction") ?? Score("ConvictionPillar"),
                LegacyInsider: Score("InsiderActivity"),
                Upside: meta.ExpectedUpsidePercentage ?? 0,
                RsRating: meta.RsRating,
                EpsBeatStreak: meta.EpsBeatStreak ?? 0,
                RevenueBeatStreak: meta.RevenueBeatStreak ?? 0);
        }
    }

    private static void AddFoundationInsights(in InsightContext ctx, List<StockInsightItem> items)
    {
        if (ctx.Profitability is not null)
        {
            if (ctx.Profitability >= 75)
                items.Add(new("foundation", $"High profitability ({ctx.Profitability:F1}) — strong margins, ROE and free cash flow",
                    "Novy-Marx 2013: gross profitability is the single most reliable long-term return predictor."));
            else if (ctx.Profitability <= 30)
                items.Add(new("risk", $"Weak profitability ({ctx.Profitability:F1}) — margins and capital returns below benchmark",
                    "Low ROE or negative FCF suggests the business is not yet earning its cost of capital."));
        }
        else if ((ctx.LegacyFundamental ?? 0) >= 70)
        {
            items.Add(new("foundation", $"Solid fundamentals ({ctx.LegacyFundamental:F1})", "Favorable P/E, ROE and balance sheet metrics."));
        }

        if (ctx.BalanceSheet is not null)
        {
            if (ctx.BalanceSheet >= 75)
                items.Add(new("foundation", $"Fortress balance sheet ({ctx.BalanceSheet:F1}) — low leverage and high Piotroski health score",
                    "Piotroski F-Score, debt trend and interest coverage all above threshold."));
            else if (ctx.BalanceSheet <= 30)
                items.Add(new("risk", $"Balance sheet under stress ({ctx.BalanceSheet:F1}) — leverage or liquidity concerns flagged",
                    "Piotroski score is low or debt trend is worsening. Review debt-to-equity and current ratio."));
        }

        if (ctx.CompoundGrowth is not null)
        {
            if (ctx.CompoundGrowth >= 70)
                items.Add(new("foundation", $"Strong compounding growth ({ctx.CompoundGrowth:F1}) — revenue and EPS growing at above-market CAGR",
                    "Multi-year CAGR backed by an expanding gross margin suggests a widening moat."));
            else if (ctx.CompoundGrowth <= 30)
                items.Add(new("risk", $"Weak historical growth ({ctx.CompoundGrowth:F1}) — compounding thesis is not yet established",
                    "Revenue or EPS CAGR is below benchmark; the business has not demonstrated sustained reinvestment returns."));
        }
        else if ((ctx.LegacyGrowth ?? 0) >= 65)
        {
            items.Add(new("foundation", $"Positive growth trajectory ({ctx.LegacyGrowth:F1})", "Revenue and EPS growth on track."));
        }

        if (ctx.CapitalEfficiency is not null && ctx.CapitalEfficiency >= 68)
            items.Add(new("foundation", $"Capital deployed efficiently ({ctx.CapitalEfficiency:F1}) — strong earnings quality and reasonable PEG",
                "High OCF/NI ratio means earnings are real, not accounting artefacts (Sloan accruals anomaly)."));

        if (ctx.Valuation is not null)
        {
            if (ctx.Valuation >= 68)
                items.Add(new("foundation", $"Valuation is reasonable ({ctx.Valuation:F1}) — no premium compression risk at current levels",
                    "P/E, TipRanks fundamental score and institutional ownership all suggest fair or attractive pricing."));
            else if (ctx.Valuation <= 28)
                items.Add(new("risk", $"Valuation looks stretched ({ctx.Valuation:F1}) — multiple expansion is already priced in",
                    "P/E is elevated relative to growth; a miss or guidance cut could compress the multiple sharply."));
        }
    }

    private static void AddOpportunityInsights(in InsightContext ctx, List<StockInsightItem> items)
    {
        if (ctx.PriceMomentum is not null)
        {
            if (ctx.PriceMomentum >= 75)
                items.Add(new("opportunity", $"Strong price momentum ({ctx.PriceMomentum:F1}) — high RS Rating with SMAs aligned upward",
                    "Jegadeesh & Titman 1993: top-decile momentum stocks outperform by 1–1.5% per month over the next 3–12 months."));
            else if (ctx.PriceMomentum <= 30)
                items.Add(new("risk", $"Price momentum is deteriorating ({ctx.PriceMomentum:F1}) — below key moving averages",
                    "RS Rating and SMA alignment are weak; the stock is losing ground relative to the broader market."));
        }
        else
        {
            if ((ctx.LegacyMomentum ?? 0) >= 70)
                items.Add(new("opportunity", $"Strong price momentum ({ctx.LegacyMomentum:F1})", "Technical trend and 12-month return above peers."));
            if ((ctx.RsRating ?? 0) >= 80)
                items.Add(new("opportunity", $"RS Rating {ctx.RsRating:F0} — top-quintile 12-month price performer", null));
        }

        if (ctx.EarningsCatalyst is not null)
        {
            if (ctx.EarningsCatalyst >= 70)
                items.Add(new("opportunity", $"Earnings engine firing ({ctx.EarningsCatalyst:F1}) — beat streak building and estimates revised upward",
                    "Bernard & Thomas 1989: post-earnings drift (PEAD) is strongest when beats are consecutive and analysts are upgrading."));
        }
        else
        {
            if (ctx.EpsBeatStreak >= 3)
                items.Add(new("opportunity", $"EPS beat streak: {ctx.EpsBeatStreak} consecutive quarters",
                    "Consistent earnings delivery above analyst estimates — the strongest single earnings-quality signal."));
            if (ctx.RevenueBeatStreak >= 2)
                items.Add(new("opportunity", $"Revenue beat streak: {ctx.RevenueBeatStreak} quarters", null));
        }

        if (ctx.SmartMoney is not null)
        {
            if (ctx.SmartMoney >= 70)
                items.Add(new("opportunity", $"Smart money is accumulating ({ctx.SmartMoney:F1}) — insider buying and institutional inflows are both positive",
                    "Lakonishok & Lee 2001: cluster insider buying is the strongest insider signal; hedge fund accumulation adds conviction."));
            else if (ctx.SmartMoney <= 28)
                items.Add(new("risk", $"Smart money flow is absent ({ctx.SmartMoney:F1}) — no institutional accumulation signal",
                    "Neither insiders nor hedge funds are buying. Low flow can precede distribution."));
        }
        else if ((ctx.LegacyInsider ?? 0) >= 60)
        {
            items.Add(new("opportunity", $"Net insider buying (score {ctx.LegacyInsider:F1})",
                "Multiple insiders acquiring shares in the last 90 days."));
        }

        if (ctx.Breakout is not null && ctx.Breakout >= 70)
            items.Add(new("opportunity", $"Breakout conditions forming ({ctx.Breakout:F1}) — near 52-week high with improving sentiment and estimate revisions",
                "O'Neil CAN SLIM: stocks that break out to 52-week highs with above-average volume have the highest odds of sustained runs."));

        if (ctx.LegacyConviction is not null && ctx.EarningsCatalyst is null)
        {
            if ((ctx.LegacyConviction ?? 0) >= 70)
                items.Add(new("opportunity", $"High analyst conviction ({ctx.LegacyConviction:F1})", "Broad buy consensus with strong price target."));
        }

        if (ctx.Upside >= 0.15 && ctx.PriceMomentum is null)
            items.Add(new("opportunity", $"{ctx.Upside * 100:F1}% expected upside to consensus target", null));
    }

    private static void AddRiskInsights(in InsightContext ctx, double? shortInterestPercent, SellAnalysis? sellAnalysis, List<StockInsightItem> items)
    {
        foreach (var c in (sellAnalysis?.Conditions ?? []).Where(c => c.IsMet))
            items.Add(new("risk", c.Description, c.Detail));

        if ((shortInterestPercent ?? 0) >= 0.20)
            items.Add(new("risk", $"High short interest: {(shortInterestPercent ?? 0) * 100:F1}% of float",
                "Conviction score is penalised. Elevated squeeze potential but also indicates strong bearish conviction."));
        if (ctx.Upside < -0.05)
            items.Add(new("risk", $"Negative expected upside ({ctx.Upside * 100:F1}%)", "Analyst consensus price target is below the current price."));
        if ((ctx.LegacyConviction ?? 100) < 40 && (ctx.LegacyConviction ?? 100) > 0)
            items.Add(new("risk", $"Weak analyst conviction ({ctx.LegacyConviction:F1})", null));
    }

    // ── Short interest classification ─────────────────────────────────────────────
    /// Classifies short interest into a CSS class and tooltip string so the frontend
    /// needs no threshold knowledge. Thresholds match the scoring-engine penalty steps
    /// (30 % hard-cap, 20 % −15 %, 10 % −5 %) so the chip label and the score always agree.
    /// Returns (empty, empty) when <paramref name="shortInterestPercent"/> is null.
    /// </summary>
    internal static (string CssClass, string Tooltip) ClassifyShortInterest(
        double? shortInterestPercent,
        double? shortRatioDays)
    {
        if (shortInterestPercent is not double si) return (string.Empty, string.Empty);

        var pct = (si * 100).ToString("F1");
        var tip = $"{pct}% of float is sold short.";
        if (shortRatioDays.HasValue)
            tip += $" Short ratio: {shortRatioDays.Value:F1} days to cover.";

        string cssClass;
        if (si >= 0.30)
        {
            cssClass = "danger";
            tip += " Very high — conviction score is hard-capped at 40. Elevated squeeze risk or strong bearish signal.";
        }
        else if (si >= 0.20)
        {
            cssClass = "warn";
            tip += " High — conviction score is penalised −15%.";
        }
        else if (si >= 0.10)
        {
            cssClass = "caution";
            tip += " Moderate — conviction score is penalised −5%.";
        }
        else
        {
            cssClass = "ok";
            tip += " Low short interest.";
        }

        return (cssClass, tip);
    }

    // ── Sell analysis ─────────────────────────────────────────────────────────────
    /// <summary>
    /// Pure function — no I/O.  Returns a <see cref="SellAnalysis"/> with each condition
    /// independently assessed so the UI can display all active warnings simultaneously.
    /// </summary>
    /// <param name="overallScore">Current overall score (0–100).</param>
    /// <param name="momentumScore">Current momentum dimension score (0–100).</param>
    /// <param name="convictionScore">Current analyst-conviction dimension score (0–100).</param>
    /// <param name="velocity">Overall score velocity (Δpoints over last N days). Negative = deteriorating.</param>
    /// <param name="relativeReturn7d">Stock 7d return minus SPY 7d return (percentage points). Null when benchmark prices are unavailable.</param>
    /// <param name="expectedUpsidePercent">Analyst consensus upside as a fraction (e.g. −0.05 = 5 % above target). Null when unavailable.</param>
    /// <param name="recentPrices">
    /// Recent closing prices ordered <b>descending</b> (index 0 = latest).
    /// At least 7 entries needed for the 7-day condition; 50 for the 50-day MA condition.
    /// </param>
    /// <param name="options">Scoring options carrying all thresholds.</param>
    internal static SellAnalysis ComputeSellAnalysis(
        double? overallScore,
        double? momentumScore,
        double? convictionScore,
        double? velocity,
        double? relativeReturn7d,
        double? expectedUpsidePercent,
        IReadOnlyList<Data.Abstractions.Entities.StockPrice> recentPrices,
        StockAnalysisOptions options,
        StockAnalysisData? data = null)
    {
        var conditions = new List<SellCondition>(12)
        {
            EvaluateThesisCollapsed(overallScore, options),
            EvaluateScoreDropVelocity(velocity, options),
            EvaluateRelativeUnderperformance(relativeReturn7d, options),
            EvaluateUpsideExhausted(expectedUpsidePercent, options),
            EvaluateBelow50dMovingAverage(recentPrices, options),
            EvaluatePriceDrop7d(recentPrices, options),
            EvaluateConsecutiveDownDays(recentPrices, options),
            EvaluateOverextension(recentPrices, data),
            EvaluateVolumeDivergence(recentPrices),
            EvaluateInsiderSellingCluster(data),
            EvaluateEstimateCut(data)
        };

        return new SellAnalysis(conditions.Any(c => c.IsMet), conditions);
    }

    private static SellCondition EvaluateThesisCollapsed(double? overallScore, StockAnalysisOptions options)
    {
        var threshold = options.ExitSignalCollapseScore;
        var isMet = overallScore.HasValue && overallScore.Value <= threshold;
        return new SellCondition(
            "ThesisCollapsed",
            $"Overall score at or below {threshold:F0} — the investment thesis has broken down.",
            isMet,
            overallScore.HasValue
                ? $"{overallScore.Value:F1} vs ≤{threshold:F0} threshold"
                : "Overall score unavailable");
    }

    private static SellCondition EvaluateScoreDropVelocity(double? velocity, StockAnalysisOptions options)
    {
        var threshold = options.ExitSignalVelocityThreshold;
        var isMet = velocity.HasValue && velocity.Value <= -threshold;
        return new SellCondition(
            "ScoreDropVelocity",
            $"Overall score dropped ≥{threshold:F0} points in the last {options.ScoreVelocityWindowDays} days.",
            isMet,
            velocity.HasValue
                ? $"{velocity.Value:+0.0;-0.0} pts vs ≤−{threshold:F0} threshold"
                : "Score velocity unavailable");
    }

    private static SellCondition EvaluateRelativeUnderperformance(double? relativeReturn7d, StockAnalysisOptions options)
    {
        var threshold = options.SellRelativeUnderperformancePct;
        var isMet = relativeReturn7d.HasValue && relativeReturn7d.Value <= threshold;
        return new SellCondition(
            "RelativeUnderperformance7d",
            $"Stock underperformed the market (SPY) by {Math.Abs(threshold):F0}+ percentage points over the last 7 trading days.",
            isMet,
            relativeReturn7d.HasValue
                ? $"Relative return {relativeReturn7d.Value:+0.0;-0.0} pp vs ≤{threshold:F0} pp threshold"
                : "SPY benchmark prices unavailable");
    }

    private static SellCondition EvaluateUpsideExhausted(double? expectedUpsidePercent, StockAnalysisOptions options)
    {
        var threshold = options.SellUpsideExhaustedThreshold;
        var isMet = expectedUpsidePercent.HasValue && expectedUpsidePercent.Value <= threshold;
        var pctStr = expectedUpsidePercent.HasValue ? $"{expectedUpsidePercent.Value * 100:+0.0;-0.0}%" : "n/a";
        return new SellCondition(
            "UpsideExhausted",
            "Stock has risen above the analyst consensus price target — the bull thesis is fully priced in.",
            isMet,
            expectedUpsidePercent.HasValue
                ? $"Expected upside {pctStr} vs ≤{threshold * 100:F0}% threshold"
                : "Upside data unavailable");
    }

    private static SellCondition EvaluateBelow50dMovingAverage(
        IReadOnlyList<Data.Abstractions.Entities.StockPrice> recentPrices, StockAnalysisOptions options)
    {
        var thresholdPct = options.SellBelowMa50ThresholdPct / 100.0;
        bool isMet = false;
        string detail;
        if (recentPrices.Count >= 50 && recentPrices[0].Close > 0)
        {
            var ma50 = (double)recentPrices.Take(50).Average(p => p.Close);
            var deviation = ((double)recentPrices[0].Close - ma50) / ma50;
            isMet = deviation <= -thresholdPct;
            detail = $"{deviation * 100:+0.0;-0.0}% vs 50d MA vs ≤−{options.SellBelowMa50ThresholdPct:F0}% threshold";
        }
        else
        {
            detail = "Insufficient price history (need ≥50 days)";
        }
        return new SellCondition(
            "Below50dMA",
            $"Price is more than {options.SellBelowMa50ThresholdPct:F0}% below its 50-day moving average — intermediate uptrend has broken down.",
            isMet, detail);
    }

    private static SellCondition EvaluatePriceDrop7d(
        IReadOnlyList<Data.Abstractions.Entities.StockPrice> recentPrices, StockAnalysisOptions options)
    {
        var threshold = options.SellPriceDrop7dThresholdPct / 100.0;
        bool isMet = false;
        string detail;
        if (recentPrices.Count >= 7 && recentPrices[6].Close > 0)
        {
            var drop = (double)((recentPrices[0].Close - recentPrices[6].Close) / recentPrices[6].Close);
            isMet = drop <= -threshold;
            detail = $"{drop * 100:+0.0;-0.0}% (7d) vs ≤−{options.SellPriceDrop7dThresholdPct:F0}% threshold";
        }
        else
        {
            detail = "Insufficient price history (need ≥7 days)";
        }
        return new SellCondition(
            "PriceDropSharp7d",
            $"Price dropped more than {options.SellPriceDrop7dThresholdPct:F0}% over the last 7 trading days.",
            isMet, detail);
    }

    private static SellCondition EvaluateConsecutiveDownDays(
        IReadOnlyList<Data.Abstractions.Entities.StockPrice> recentPrices, StockAnalysisOptions options)
    {
        var triggerCount = options.SellConsecutiveDownDaysTrigger;
        var consecutiveDown = 0;
        for (var i = 0; i < recentPrices.Count - 1 && consecutiveDown < triggerCount; i++)
        {
            if (recentPrices[i].Close < recentPrices[i + 1].Close)
                consecutiveDown++;
            else
                break;
        }
        return new SellCondition(
            "ConsecutiveDownDays",
            $"{triggerCount}+ consecutive trading days with a lower closing price.",
            consecutiveDown >= triggerCount,
            $"{consecutiveDown} consecutive down day(s) vs ≥{triggerCount} trigger");
    }

    private static SellCondition EvaluateOverextension(
        IReadOnlyList<Data.Abstractions.Entities.StockPrice> recentPrices, StockAnalysisData? data)
    {
        var fv = data?.LatestFinviz;
        bool isMet = false;
        string detail;
        if (fv?.Rsi14 is double rsi && recentPrices.Count >= 50 && recentPrices[0].Close > 0)
        {
            var prices50 = recentPrices.Take(50).Select(p => (double)p.Close).ToList();
            var ma50 = prices50.Average();
            var stdDev = Math.Sqrt(prices50.Average(p => (p - ma50) * (p - ma50)));
            var currentPrice = (double)recentPrices[0].Close;
            var sigmasAbove = stdDev > 0 ? (currentPrice - ma50) / stdDev : 0;
            isMet = rsi > 75 && sigmasAbove > 2.0;
            detail = $"RSI {rsi:F1}, price {sigmasAbove:F1}σ above 50d MA";
        }
        else
        {
            detail = "RSI or price history unavailable";
        }
        return new SellCondition(
            "Overextension",
            "Stock is overextended — RSI above 75 with price more than 2 standard deviations above 50d MA.",
            isMet, detail);
    }

    private static SellCondition EvaluateVolumeDivergence(
        IReadOnlyList<Data.Abstractions.Entities.StockPrice> recentPrices)
    {
        bool isMet = false;
        string detail;
        if (recentPrices.Count >= 20)
        {
            var last5 = recentPrices.Take(5).ToList();
            var prev15 = recentPrices.Skip(5).Take(15).ToList();
            var priceHigher = last5.Max(p => p.Close) >= prev15.Max(p => p.Close);
            var avgVolRecent = last5.Average(p => (double)p.Volume);
            var avgVolPrior = prev15.Average(p => (double)p.Volume);
            var volumeDecline = avgVolPrior > 0 ? (avgVolRecent - avgVolPrior) / avgVolPrior : 0;
            isMet = priceHigher && volumeDecline < -0.20;
            detail = $"Volume change {volumeDecline * 100:F1}% while price at recent highs";
        }
        else
        {
            detail = "Insufficient price history (need ≥20 days)";
        }
        return new SellCondition(
            "VolumeDivergence",
            "Price is making new highs but volume is declining by 20%+ — distribution may be occurring.",
            isMet, detail);
    }

    private static SellCondition EvaluateInsiderSellingCluster(StockAnalysisData? data)
    {
        bool isMet = false;
        string detail;
        if (data is not null)
        {
            var cutoff = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-30));
            var recentSells = data.InsiderTransactions
                .Where(t => t.Date >= cutoff &&
                            string.Equals(t.TransactionType, "Sell", StringComparison.OrdinalIgnoreCase))
                .ToList();
            var distinctSellers = recentSells.Select(t => t.InsiderName).Distinct().Count();
            isMet = distinctSellers >= 3;
            detail = $"{distinctSellers} distinct insider seller(s) in last 30 days";
        }
        else
        {
            detail = "Insider transaction data unavailable";
        }
        return new SellCondition(
            "InsiderSellingCluster",
            "3+ distinct insiders sold shares in the last 30 days — coordinated selling is a strong warning.",
            isMet, detail);
    }

    private static SellCondition EvaluateEstimateCut(StockAnalysisData? data)
    {
        bool isMet = false;
        string detail;
        if (data?.AnalystRatings is { Count: > 0 } ratings)
        {
            var cutoff = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-30));
            var recentRevisions = ratings
                .Where(r => r.Date >= cutoff && r.PriceTarget.HasValue && r.PreviousPriceTarget.HasValue && r.PreviousPriceTarget > 0)
                .ToList();

            if (recentRevisions.Count >= 2)
            {
                var avgCut = recentRevisions
                    .Average(r => (double)(r.PriceTarget!.Value - r.PreviousPriceTarget!.Value) / (double)r.PreviousPriceTarget.Value);
                isMet = avgCut <= -0.05;
                detail = $"Average PT revision {avgCut * 100:F1}% across {recentRevisions.Count} analyst(s)";
            }
            else
            {
                detail = "Fewer than 2 recent analyst revisions";
            }
        }
        else
        {
            detail = "Analyst rating data unavailable";
        }
        return new SellCondition(
            "EstimateCut",
            "Analyst price targets cut by an average of 5%+ in the last 30 days — earnings expectations are deteriorating.",
            isMet, detail);
    }
}
