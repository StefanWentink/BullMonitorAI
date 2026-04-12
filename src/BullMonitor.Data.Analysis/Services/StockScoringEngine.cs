using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Configuration;
using BullMonitor.Data.Analysis.Models;

namespace BullMonitor.Data.Analysis.Services;

/// <summary>
/// Pure, stateless scoring logic.  Engine factories return <see cref="ScoreDimension"/> nodes
/// directly; leaf scores are on a 0–100 scale.  <see cref="WeightedDimensionScore"/> re-normalises
/// weights dynamically when data is missing so the result is always a fair 0–100 regardless of
/// provider coverage.
/// </summary>
internal static class StockScoringEngine
{
    internal static (IReadOnlyList<ScoreDimension> Dimensions, decimal? RawPriceTarget, decimal? ExpectedPrice, int AnalystCount, int? DaysUntilEarnings) Compute(
        this StockAnalysisData data,
        StockAnalysisOptions options)
    {
        var z = data.LatestZacks;
        var tr = data.LatestTipRanks;
        var p = data.LatestPrice;
        var f = data.LatestFmp;
        var y = data.LatestYahoo;

        var analystConviction = ComputeAnalystConvictionDimension(tr, f, y, options);

        // Short interest modifier — applied to conviction before the overall roll-up.
        analystConviction = ApplyShortInterestModifier(analystConviction, tr?.ShortInterestPercent, options);

        var momentum = ComputeMomentumDimension(z, tr, p, data.RsRating, options);
        var fundamental = ComputeFundamentalDimension(z, tr, options);
        var growth = ComputeGrowthDimension(z, tr, options);
        var income = ComputeIncomeDimension(z, tr, options);
        var sentiment = ComputeSentimentDimension(tr, options);
        var aiInsight = ComputeAiInsightDimension(tr, options);
        var insiderActivity = ComputeInsiderActivityDimension(tr, options);
        var overall = ComputeOverallDimension(analystConviction, momentum, fundamental, growth, sentiment, aiInsight, insiderActivity, options);

        // Earnings risk penalty — quadratic taper across the configured window.
        int? daysUntilEarnings = null;
        if (z?.NextEarningsDate is DateTime earningsDate)
        {
            var daysRaw = (int)(earningsDate.Date - DateTime.UtcNow.Date).TotalDays;
            if (daysRaw >= 0) daysUntilEarnings = daysRaw;
        }

        if (daysUntilEarnings is int due && due <= options.EarningsRiskWindowDays && overall is not null)
        {
            var window = (double)options.EarningsRiskWindowDays;
            var fraction = (window - due) / window;                    // 1.0 on eve, ~0 at window edge
            var penalty = options.EarningsMaxPenaltyPct * fraction * fraction;  // quadratic
            overall = overall with { Score = Math.Round(overall.Score!.Value * (1.0 - penalty), 1) };
        }

        var (expectedPrice, rawPriceTarget, analystCount) = ComputeExpectedPrice(data, options);

        var dimensions = new List<ScoreDimension>(9);
        if (overall is not null) dimensions.Add(overall);
        if (analystConviction is not null) dimensions.Add(analystConviction);
        if (momentum is not null) dimensions.Add(momentum);
        if (fundamental is not null) dimensions.Add(fundamental);
        if (growth is not null) dimensions.Add(growth);
        if (sentiment is not null) dimensions.Add(sentiment);
        if (aiInsight is not null) dimensions.Add(aiInsight);
        if (insiderActivity is not null) dimensions.Add(insiderActivity);
        if (income is not null) dimensions.Add(income);

        return (dimensions, rawPriceTarget, expectedPrice, analystCount, daysUntilEarnings);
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
        TipRanksRating? t, FmpRating? f, YahooRating? y,
        StockAnalysisOptions options)
    {
        // TipRanks: calibrated consensus label anchors the conviction reading
        double? tipRanksScore = ConsensusLabelToScore(t?.AnalystConsensusLabel);

        // TipRanks: asymmetric buy/hold/sell ratio with coverage discount
        double? tipRanksConsensus = ComputeAsymmetricAnalystScore(
            t?.AnalystBuyCount,
            t?.AnalystHoldCount,
            t?.AnalystSellCount,
            options);

        // Wall Street (FMP + Yahoo): same asymmetric formula, averaged when both present
        var wsValues = new List<double>(2);
        if (f is not null) { var r = AsymmetricBuyRatio(f.BuyCount, f.HoldCount, f.SellCount, options); if (r.HasValue) wsValues.Add(r.Value); }
        if (y is not null) { var r = AsymmetricBuyRatio(y.BuyCount, y.HoldCount, y.SellCount, options); if (r.HasValue) wsValues.Add(r.Value); }
        double? wallStreetScore = wsValues.Count > 0 ? wsValues.Average() : null;

        ScoreDimension[] leaves =
        [
            Leaf("ConsensusLabel", "TipRanks calibrated consensus label (Strong Buy … Strong Sell)",  0, tipRanksScore,    0.35),
            Leaf("AnalystRatio",   "Asymmetric buy/hold/sell ratio with coverage discount",            1, tipRanksConsensus, 0.45),
            Leaf("WallStreet",     "Averaged FMP and Yahoo asymmetric analyst ratios",                 2, wallStreetScore,  0.20),
        ];

        var score = WeightedDimensionScore(leaves);
        return score.HasValue
            ? new ScoreDimension("AnalystConviction", "Conviction",
                "Analyst buy/hold/sell conviction from TipRanks calibrated consensus label (35 %) and asymmetric ratio (45 %), plus FMP/Yahoo Wall Street reinforcement (20 %). Sells penalised 2×; thin coverage discounted via √(n/12).",
                1, score, options.AnalystConvictionWeight, leaves)
            : null;
    }

    /// <summary>
    /// Asymmetric analyst conviction for the TipRanks component.
    /// <para>
    /// Numerator = <c>buy + 0.5 × hold</c>: holds are weakly bullish (analysts rarely say sell,
    /// so a hold often implies mild caution).
    /// Denominator = <c>buy + hold + SellPenaltyFactor × sell</c>: each sell expands the denominator
    /// proportionally, pushing the score down.  Higher penalty always lowers the score for
    /// sell-heavy stocks — the relationship is monotone, unlike additive normalizations.
    /// Coverage below <see cref="StockAnalysisOptions.AnalystCoverageReference"/> is discounted
    /// via <c>sqrt(total / reference)</c> so thin coverage cannot masquerade as high conviction.
    /// The result is blended 60 % label / 40 % ratio when a calibrated TipRanks label is present.
    /// </para>
    /// </summary>
    private static double? ComputeAsymmetricAnalystScore(
        int? buy, int? hold, int? sell, StockAnalysisOptions options)
    {
        if (buy is null || hold is null || sell is null)
            return null; // no count data — fall back to label alone (no coverage discount)

        var total = buy.Value + hold.Value + sell.Value;
        if (total == 0) return null;

        var effectiveBuys = (double)buy.Value + 0.5 * hold.Value;
        var effectiveTotal = (double)buy.Value + hold.Value + options.SellPenaltyFactor * sell.Value;
        var normalized = effectiveBuys / effectiveTotal;

        // Coverage discount: sqrt(total / reference), clamped at 1.0
        var coverage = Math.Min(1.0, Math.Sqrt((double)total / options.AnalystCoverageReference));

        return normalized * coverage;
    }

    /// <summary>
    /// Asymmetric buy ratio without a label anchor — used for FMP and Yahoo Wall Street counts
    /// where no calibrated consensus label is available.
    /// </summary>
    private static double? AsymmetricBuyRatio(int buy, int hold, int sell, StockAnalysisOptions options)
    {
        var total = buy + hold + sell;
        if (total == 0) return null;

        var effectiveBuys = (double)buy + 0.5 * hold;
        var effectiveTotal = (double)buy + hold + options.SellPenaltyFactor * sell;
        var normalized = effectiveBuys / effectiveTotal;
        var coverage = Math.Min(1.0, Math.Sqrt((double)total / options.AnalystCoverageReference));
        return normalized * coverage;
    }

    // ── Short Interest modifier ───────────────────────────────────────────────────
    // Applied to conviction after it is computed but before the overall roll-up.
    //
    //   < 10 % float short  → no adjustment
    //   10–20 %             → −5 % of score  (mild bearish signal)
    //   20–30 %             → −15 % of score (notable short pressure)
    //   > 30 %              → hard cap at 40 (heavy short interest overrides analyst optimism)

    private static ScoreDimension? ApplyShortInterestModifier(
        ScoreDimension? conviction,
        decimal? shortInterestPercent,
        StockAnalysisOptions options)
    {
        if (conviction?.Score is null || shortInterestPercent is null)
            return conviction;

        var si = (double)shortInterestPercent.Value;

        if (si >= options.ShortInterestVeryHighThreshold)
            return conviction with { Score = Math.Round(Math.Min(conviction.Score.Value, 40.0), 1) };

        if (si >= options.ShortInterestHighThreshold)
            return conviction with { Score = Math.Round(conviction.Score.Value * (1.0 - 0.15), 1) };

        if (si >= options.ShortInterestModerateThreshold)
            return conviction with { Score = Math.Round(conviction.Score.Value * (1.0 - 0.05), 1) };

        return conviction;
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

        // Is the current price above each moving average, and are the SMAs stacked correctly?
        double? smaScore = null;
        double? currentPrice = null;
        if (price?.Close is decimal pc) currentPrice = (double)pc;
        else if (zackRating?.Last is decimal zl) currentPrice = (double)zl;

        if (currentPrice.HasValue && tipranksRating is not null)
        {
            var points = 0;
            var count = 0;
            // Price vs each SMA: 1 pt each
            if (tipranksRating.TechnicalSma21.HasValue) { count++; if (currentPrice.Value > tipranksRating.TechnicalSma21.Value) points++; }
            if (tipranksRating.TechnicalSma50.HasValue) { count++; if (currentPrice.Value > tipranksRating.TechnicalSma50.Value) points++; }
            if (tipranksRating.TechnicalSma200.HasValue) { count++; if (currentPrice.Value > tipranksRating.TechnicalSma200.Value) points++; }
            // Golden-cross alignment bonuses: 1 pt each when faster SMA is above slower SMA
            if (tipranksRating.TechnicalSma21.HasValue && tipranksRating.TechnicalSma50.HasValue) { count++; if (tipranksRating.TechnicalSma21.Value > tipranksRating.TechnicalSma50.Value) points++; }
            if (tipranksRating.TechnicalSma50.HasValue && tipranksRating.TechnicalSma200.HasValue) { count++; if (tipranksRating.TechnicalSma50.Value > tipranksRating.TechnicalSma200.Value) points++; }
            if (count > 0) smaScore = (double)points / count;
        }

        // 52-week range position: 0 = at annual low, 1 = at or above annual high (new 52W high is very bullish).
        double? fiftyTwoWeekRangeScore = null;
        if (zackRating?.FiftyTwoWeekHigh is decimal fwkHigh &&
            zackRating.FiftyTwoWeekLow is decimal fwkLow &&
            fwkHigh > fwkLow &&
            currentPrice.HasValue)
        {
            var position = (currentPrice.Value - (double)fwkLow) / ((double)fwkHigh - (double)fwkLow);
            fiftyTwoWeekRangeScore = Math.Clamp(position, 0.0, 1.0);
        }

        // TipRanks Technical Score (0–100) → (0–1)
        double? technicalScore = tipranksRating?.TechnicalScore is int ts
            ? ts / 100.0
            : null;

        // Investor portfolio allocation changes (fractions; e.g. 0.02 = +2 %).
        // Map ±5 % range to [0, 1]: −5 % → 0.0, neutral → 0.5, +5 % → 1.0.
        double? investor7dScore = tipranksRating?.InvestorChange7Days is double c7
            ? Math.Clamp((c7 + 0.05) / 0.10, 0.0, 1.0)
            : null;

        double? investor30dScore = tipranksRating?.InvestorChange30Days is double c30
            ? Math.Clamp((c30 + 0.05) / 0.10, 0.0, 1.0)
            : null;

        // Acceleration: positive when 7-day pace exceeds 30-day (investors buying at increasing rate).
        double? investorAccelScore = null;
        if (tipranksRating?.InvestorChange7Days is double ac7 && tipranksRating.InvestorChange30Days is double ac30)
        {
            var accel = ac7 - ac30;
            investorAccelScore = Math.Clamp((accel + 0.05) / 0.10, 0.0, 1.0);
        }

        ScoreDimension[] leaves =
        [
            Leaf("RsRating",             "Percentile rank of 12-month price performance vs all tracked stocks (80+ = top-quintile outperformer). Market-adjusted: a 10% gain in a flat market scores higher than the same gain when peers are up 30%.",
                 0, rsScore,             options.RsMomentumWeight),
            Leaf("SmaPosition",          "Price vs SMA-21/50/200 (1 pt each) plus golden-cross alignment bonuses SMA21>SMA50 and SMA50>SMA200 (1 pt each) — max 5 pts",
                 1, smaScore,            0.50),
            Leaf("TechnicalScore",       "TipRanks composite technical score 0–100 incorporating breadth, momentum and trend indicators",
                 2, technicalScore,      0.40),
            Leaf("FiftyTwoWeekRange",    "Position within the 52-week high/low band: 0 = at annual low, 100 = at or above annual high. Sustained strength shows as consistently high range position.",
                 3, fiftyTwoWeekRangeScore, 0.20),
            Leaf("InvestorChange7d",     "Short-term 7-day change in investor portfolio allocation (−5 % → 0 pts, neutral → 50 pts, +5 % → 100 pts)",
                 4, investor7dScore,     0.15),
            Leaf("InvestorChange30d",    "Mid-term 30-day change in investor portfolio allocation — captures sustained directional conviction",
                 5, investor30dScore,    0.12),
            Leaf("InvestorAcceleration", "Difference between 7-day and 30-day allocation changes — positive when investors are increasing allocation at an accelerating pace",
                 6, investorAccelScore,  0.10),
        ];

        var score = WeightedDimensionScore(leaves);
        return score.HasValue
            ? new ScoreDimension("Momentum", "Momentum",
                "Price trend strength: RS Rating percentile (dominant signal, market-adjusted), SMA-21/50/200 position with golden-cross alignment bonuses, TipRanks Technical Score, 52-week range position, and investor portfolio allocation flows (7d, 30d, acceleration).",
                2, score, options.MomentumWeight, leaves)
            : null;
    }

    // ── Fundamental ───────────────────────────────────────────────────────────────
    // Sources: P/E ratio (0.25), PEG ratio (0.20), P/B ratio (0.10), P/S ratio (0.10),
    //          Return on Equity (0.20), TipRanks fundamental score (0.20).
    // P/S added: fills the scoring gap for loss-making companies where P/E is null/negative.

    private static ScoreDimension? ComputeFundamentalDimension(ZacksRating? z, TipRanksRating? t, StockAnalysisOptions options)
    {
        // Prefer TipRanks trailing P/E; fall back to Zacks forward P/E
        var pe = t?.Pe ?? (z?.ForwardPeRatio is decimal fpe ? (double)fpe : (double?)null);
        double? peScore = pe.HasValue ? ScorePeRatio(pe.Value) : null;
        double? pegScore = t?.PegRatio is double peg ? ScorePegRatio(peg) : null;
        double? pbScore = t?.PriceToBook is double pb ? ScorePriceToBook(pb) : null;
        double? psScore = t?.PriceToSales is double ps ? ScorePriceToSales(ps) : null;
        double? roeScore = t?.ReturnOnEquity is double roe ? ScoreReturnOnEquity(roe) : null;

        // TipRanks FundamentalScore (0–100) → (0–1)
        double? tipFundScore = t?.FundamentalScore is double fs ? fs / 100.0 : null;

        ScoreDimension[] leaves =
        [
            Leaf("PeRatio",             "Price-to-earnings ratio scoring curve",                                              0, peScore,      0.25),
            Leaf("PegRatio",            "Price/earnings-to-growth (PEG < 1 is the Peter Lynch sweet spot)",                   1, pegScore,     0.20),
            Leaf("PriceToBook",         "Price-to-book ratio (< 1 = trading below asset value)",                              2, pbScore,      0.10),
            Leaf("PriceToSales",        "Price-to-sales ratio — useful when P/E is negative; sweet spot 1–2× for most industries", 3, psScore, 0.10),
            Leaf("ReturnOnEquity",      "Return on equity % (20–30 % is peak)",                                               4, roeScore,     0.20),
            Leaf("TipRanksFundamental", "TipRanks proprietary fundamental score 0–100",                                       5, tipFundScore, 0.20),
        ];

        var score = WeightedDimensionScore(leaves);
        return score.HasValue
            ? new ScoreDimension("Fundamental", "Fundamental",
                "Valuation quality: P/E, PEG, Price/Book, Price/Sales, Return on Equity and TipRanks Fundamental Score. P/S fills the gap when earnings are negative.",
                3, score, options.FundamentalWeight, leaves)
            : null;
    }

    // ── Growth ────────────────────────────────────────────────────────────────────
    // Sources: Zacks rank revision momentum (0.20), forward EPS growth (0.25),
    //          revenue growth (0.20), analyst upside % (0.20), EPS surprise (0.15).
    //
    // ZacksRank is fundamentally an earnings estimate REVISION MOMENTUM signal —
    // Rank 1 means analysts are actively raising estimates; Rank 3 means neutral.

    private static ScoreDimension? ComputeGrowthDimension(ZacksRating? z, TipRanksRating? t, StockAnalysisOptions options)
    {
        // Zacks Rank 1 (Strong Buy revisions) → 1.0, Rank 5 (Strong Sell revisions) → 0.0
        double? zacksRankScore = z?.ZacksRank is byte rank ? (5.0 - rank) / 4.0 : null;

        double? epsGrowthScore = null;
        if (z?.EpsCurrentYearEstimate is decimal curr && z.EpsNextYearEstimate is decimal next && curr != 0)
        {
            var growth = (double)(next - curr) / Math.Abs((double)curr);
            epsGrowthScore = ScoreEpsGrowth(growth);
        }

        double? revenueGrowthScore = t?.RevenueGrowth is double rg ? ScoreRevenueGrowth(rg) : null;
        double? upsideScore = t?.AnalystUpsidePercent is double up ? ScoreAnalystUpside(up) : null;
        double? surpriseScore = z?.EpsLatestSurprise is decimal s ? ScoreEpsSurprise((double)s) : null;

        ScoreDimension[] leaves =
        [
            Leaf("ZacksRevisionMomentum", "Zacks rank as EPS estimate revision momentum signal",           0, zacksRankScore,     0.20),
            Leaf("EpsGrowth",             "Forward EPS growth from current to next year estimate",          1, epsGrowthScore,     0.25),
            Leaf("RevenueGrowth",         "Year-over-year revenue growth rate",                             2, revenueGrowthScore, 0.20),
            Leaf("AnalystUpside",         "Analyst consensus price target upside from current price",       3, upsideScore,        0.20),
            Leaf("EpsSurprise",           "Latest EPS actual vs estimate surprise",                         4, surpriseScore,      0.15),
        ];

        var score = WeightedDimensionScore(leaves);
        return score.HasValue
            ? new ScoreDimension("Growth", "Growth",
                "Forward earnings and revenue trajectory anchored by Zacks Rank revision momentum.",
                4, score, options.GrowthWeight, leaves)
            : null;
    }

    // ── Income ────────────────────────────────────────────────────────────────────
    // Sources: dividend yield curve (0.50), stability proxy (0.30), payout sustainability (0.20).
    // Excluded from OverallScore — kept as a separate signal for income investors.

    private static ScoreDimension? ComputeIncomeDimension(ZacksRating? z, TipRanksRating? t, StockAnalysisOptions options)
    {
        // Prefer Zacks DividendYield (decimal %); fall back to TipRanks Yield (double %)
        double? yield = null;
        if (z?.DividendYield is decimal dy) yield = (double)dy;
        else if (t?.Yield is double ty) yield = ty;
        double? yieldScore = yield.HasValue ? ScoreDividendYield(yield.Value) : null;

        // Stability: Zacks Rank (lower = more stable) + inverse volatility
        double? stabilityScore = null;
        if (z is not null)
        {
            var values = new List<double>(2);
            if (z.ZacksRank is byte rank) values.Add((5.0 - rank) / 4.0);
            if (z.Volatility is decimal vol && vol > 0) values.Add(Math.Max(0.0, 1.0 - (double)vol / 100.0));
            if (values.Count > 0) stabilityScore = values.Average();
        }

        // Payout sustainability: positive trailing EPS means the dividend is likely funded
        double? sustainScore = null;
        if (z?.TrailingEps is decimal eps) sustainScore = eps > 0 ? 0.8 : 0.1;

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

    // ── AI Insight ────────────────────────────────────────────────────────────────
    // Sources: TipRanks AiScore (0.40) + AiFinancial / AiTechnical / AiValuation (0.20 each)
    //          + AiEarningsCallScore (0.15) — AI sentiment analysis of the earnings call transcript.

    private static ScoreDimension? ComputeAiInsightDimension(TipRanksRating? t, StockAnalysisOptions options)
    {
        if (t is null) return null;

        double? aiScore = t.AiScore is int ai ? ai / 100.0 : null;
        double? aiFinancial = t.AiFinancialScore is int aif ? aif / 100.0 : null;
        double? aiTechnical = t.AiTechnicalScore is int ait ? ait / 100.0 : null;
        double? aiValuation = t.AiValuationScore is int aiv ? aiv / 100.0 : null;
        double? aiEarningsCall = t.AiEarningsCallScore is int aiec ? aiec / 100.0 : null;

        ScoreDimension[] leaves =
        [
            Leaf("AiScore",        "TipRanks AI composite score 0–100 primary anchor",                                0, aiScore,        0.40),
            Leaf("AiFinancial",    "TipRanks AI financial health and earnings quality assessment",                     1, aiFinancial,    0.20),
            Leaf("AiTechnical",    "TipRanks AI price chart and momentum signal assessment",                           2, aiTechnical,    0.20),
            Leaf("AiValuation",    "TipRanks AI valuation vs peers and growth prospects assessment",                   3, aiValuation,    0.20),
            Leaf("AiEarningsCall", "TipRanks AI sentiment analysis of the latest earnings call transcript",            4, aiEarningsCall, 0.15),
        ];

        var score = WeightedDimensionScore(leaves);
        return score.HasValue
            ? new ScoreDimension("AiInsight", "AI Insight",
                "TipRanks AI-derived composite: overall AI score (40 %) plus financial health, technical chart, valuation and earnings call sentiment sub-scores.",
                6, score, options.AiInsightWeight, leaves)
            : null;
    }

    // ── Insider Activity ──────────────────────────────────────────────────────────
    // Sources: asymmetric net-buyer ratio (0.55), cluster signal (0.45).
    //
    // Key design decisions:
    //   • Sells are penalised less than analyst sells (default 1.5×): insiders routinely
    //     sell for liquidity reasons whereas buys are almost always discretionary.
    //   • Coverage is discounted via sqrt(total / InsiderCoverageReference).
    //   • Cluster signal rewards 3+ distinct insiders buying independently.

    private static ScoreDimension? ComputeInsiderActivityDimension(TipRanksRating? t, StockAnalysisOptions options)
    {
        if (t?.InsiderBuyCount3M is null && t?.InsiderSellCount3M is null) return null;

        var buys = t.InsiderBuyCount3M ?? 0;
        var sells = t.InsiderSellCount3M ?? 0;
        var buyers = t.InsiderBuyersCount3M ?? 0;
        var sellers = t.InsiderSellersCount3M ?? 0;
        var total = buys + sells;

        if (total == 0) return null;

        // Asymmetric ratio: sellers penalised by InsiderSellPenaltyFactor (default 1.5)
        var effectiveTotal = (double)buyers + sellers * options.InsiderSellPenaltyFactor;
        var netBuyerRatio = effectiveTotal > 0 ? (double)buyers / effectiveTotal : 0.5;

        // Coverage discount: sqrt(total / reference), clamped at 1.0
        var coverage = Math.Min(1.0, Math.Sqrt((double)total / options.InsiderCoverageReference));
        var netScore = netBuyerRatio * coverage;

        // Cluster signal: 3+ distinct insiders buying independently = strong conviction
        double clusterScore = buyers >= 3 ? 1.0 : buyers == 2 ? 0.7 : buyers == 1 ? 0.4 : 0.0;

        ScoreDimension[] leaves =
        [
            Leaf("NetBuyerRatio", "Asymmetric ratio of insider buyers vs sellers, coverage-discounted", 0, netScore,     0.55),
            Leaf("ClusterSignal", "3+ distinct insiders buying in 90 days = 1.0; 2→0.7; 1→0.4; 0→0.0", 1, clusterScore, 0.45),
        ];

        var score = WeightedDimensionScore(leaves);
        return score.HasValue
            ? new ScoreDimension("InsiderActivity", "Insider Activity",
                "Corporate insider net-buyer ratio (55 %) and cluster signal (45 %) over 90 days. Sells penalised 1.5×; 3+ distinct buyers triggers full cluster bonus.",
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
        var f = data.LatestFmp;
        var y = data.LatestYahoo;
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

        // FMP: bell-curve blend for adjusted; plain average for raw
        if (f?.AveragePriceTarget is decimal fa)
        {
            var w = Math.Max(1, Math.Min(f.RatingEventCount, cap));
            var blended = BellCurveTarget(
                (double)fa,
                f.LowPriceTarget is decimal fl ? (double?)fl : null,
                f.HighPriceTarget is decimal fh ? (double?)fh : null);
            entries.Add((blended, w));
            rawNumerator += (double)fa * w;
            rawDenominator += w;
        }

        // Yahoo: bell-curve blend for adjusted; plain average for raw
        if (y?.AveragePriceTarget is decimal ya)
        {
            var w = Math.Max(1, Math.Min(y.RatingEventCount, cap));
            var blended = BellCurveTarget(
                (double)ya,
                y.LowPriceTarget is decimal yl ? (double?)yl : null,
                y.HighPriceTarget is decimal yh ? (double?)yh : null);
            entries.Add((blended, w));
            rawNumerator += (double)ya * w;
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

    /// <summary>
    /// Applies a triangular bell-curve weight to a provider's price target range:
    /// the consensus average receives 70 %, each tail endpoint 15 %.
    /// </summary>
    private static double BellCurveTarget(double avg, double? low, double? high) =>
        (low, high) switch
        {
            (null, null) => avg,
            (null, double h) => 0.85 * avg + 0.15 * h,
            (double l, null) => 0.85 * avg + 0.15 * l,
            (double l, double h) => 0.15 * l + 0.70 * avg + 0.15 * h,
        };

    // ── Overall ───────────────────────────────────────────────────────────────────
    // Weighted composite of the 7 scored dimensions (Income excluded).

    private static ScoreDimension? ComputeOverallDimension(
        ScoreDimension? analystConviction,
        ScoreDimension? momentum,
        ScoreDimension? fundamental,
        ScoreDimension? growth,
        ScoreDimension? sentiment,
        ScoreDimension? aiInsight,
        ScoreDimension? insiderActivity,
        StockAnalysisOptions options)
    {
        // Proxy leaf nodes carry each dimension's 0–100 score and configured weight.
        // WeightedDimensionScore handles null scores (missing data) via coverage penalty.
        ScoreDimension[] contributors =
        [
            new("AnalystConviction", "Conviction",        "", 0, analystConviction?.Score, options.AnalystConvictionWeight, []),
            new("Momentum",          "Momentum",          "", 1, momentum?.Score,          options.MomentumWeight,          []),
            new("Fundamental",       "Fundamental",       "", 2, fundamental?.Score,        options.FundamentalWeight,       []),
            new("Growth",            "Growth",            "", 3, growth?.Score,             options.GrowthWeight,            []),
            new("Sentiment",         "Sentiment",         "", 4, sentiment?.Score,          options.SentimentWeight,         []),
            new("AiInsight",         "AI Insight",        "", 5, aiInsight?.Score,          options.AiInsightWeight,         []),
            new("InsiderActivity",   "Insider Activity",  "", 6, insiderActivity?.Score,    options.InsiderActivityWeight,   []),
        ];

        var score = WeightedDimensionScore(contributors);
        return score.HasValue
            ? new ScoreDimension("Overall", "Overall",
                "Weighted composite of Conviction, Momentum, Fundamental, Growth, Sentiment, AI Insight and Insider Activity.",
                0, score, 0, [])
            : null;
    }

    // ── Core helpers ──────────────────────────────────────────────────────────────

    /// <summary>Maps machine-friendly leaf names to human-readable display labels.</summary>
    private static readonly Dictionary<string, string> LeafLabels = new()
    {
        ["ZacksRank"] = "Zacks Rank",
        ["ConsensusLabel"] = "Consensus Label",
        ["AnalystRatio"] = "Analyst Ratio",
        ["WallStreet"] = "Wall Street",
        ["RsRating"] = "RS Rating",
        ["SmaPosition"] = "SMA Alignment",
        ["FiftyTwoWeekRange"] = "52W Range",
        ["TechnicalScore"] = "Technical Score",
        ["InvestorChange7d"] = "Investor 7d",
        ["InvestorChange30d"] = "Investor 30d",
        ["InvestorAcceleration"] = "Acceleration",
        ["PeRatio"] = "P/E Ratio",
        ["PegRatio"] = "PEG Ratio",
        ["PriceToBook"] = "Price / Book",
        ["PriceToSales"] = "Price / Sales",
        ["ReturnOnEquity"] = "Return on Equity",
        ["TipRanksFundamental"] = "TipRanks Fundamental",
        ["ZacksRevisionMomentum"] = "EPS Revision Momentum",
        ["EpsGrowth"] = "EPS Growth",
        ["RevenueGrowth"] = "Revenue Growth",
        ["AnalystUpside"] = "Analyst Upside",
        ["EpsSurprise"] = "EPS Surprise",
        ["DividendYield"] = "Dividend Yield",
        ["Stability"] = "Stability",
        ["PayoutSustainability"] = "Payout Sustainability",
        ["SmartScore"] = "SmartScore",
        ["NewsSentiment"] = "News Sentiment",
        ["BloggerSignal"] = "Blogger Signal",
        ["InvestorActivity"] = "Investor Activity",
        ["AiScore"] = "AI Score",
        ["AiFinancial"] = "AI Financial",
        ["AiTechnical"] = "AI Technical",
        ["AiValuation"] = "AI Valuation",
        ["AiEarningsCall"] = "AI Earnings Call",
        ["NetBuyerRatio"] = "Net Buyer Ratio",
        ["ClusterSignal"] = "Cluster Signal",
    };

    /// <summary>Creates a leaf <see cref="ScoreDimension"/> with Score on the 0–100 scale.</summary>
    private static ScoreDimension Leaf(string name, string description, int order, double? value01, double weight) =>
        new(name, LeafLabels.GetValueOrDefault(name, name), description, order,
            value01.HasValue ? Math.Round(value01.Value * 100.0, 1) : (double?)null,
            weight, []);

    /// <summary>
    /// Computes a weighted average of <see cref="ScoreDimension"/> nodes (0–100 scale),
    /// applying a non-linear coverage penalty: <c>1 − (missingFraction)^1.5</c>.
    /// Returns null when no node has a value.
    /// </summary>
    private static double? WeightedDimensionScore(IReadOnlyList<ScoreDimension> nodes)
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

    /// <summary>Maps TipRanks' calibrated consensus label to a 0–1 score.</summary>
    private static double? ConsensusLabelToScore(string? label) =>
        label?.Trim().ToLowerInvariant() switch
        {
            "strong buy" => 1.00,
            "moderate buy" => 0.75,
            "buy" => 0.80,
            "hold" or "neutral" => 0.50,
            "moderate sell" => 0.25,
            "sell" => 0.20,
            "strong sell" => 0.05,
            _ => null,
        };

    // ── Scoring tables ────────────────────────────────────────────────────────────

    private static double ScorePeRatio(double pe) => pe switch
    {
        < 0 => 0.0,        // Negative earnings
        < 5 => 0.30,       // Suspiciously cheap — possible value trap
        < 15 => 1.0,        // Classic deep-value territory
        < 25 => 0.75,       // Fair valuation
        < 35 => 0.45,       // Paying a growth premium
        < 50 => 0.20,
        _ => 0.05,       // Very expensive
    };

    private static double ScorePegRatio(double peg) => peg switch
    {
        < 0 => 0.0,       // Negative earnings or negative growth
        < 0.5 => 0.90,      // Potentially undervalued for growth
        < 1.0 => 1.0,       // Peter Lynch sweet spot: growth at a fair price
        < 2.0 => 0.60,
        < 3.0 => 0.30,
        _ => 0.05,
    };

    private static double ScorePriceToBook(double pb) => pb switch
    {
        < 0 => 0.0,
        < 1.0 => 0.90,      // Trading below book value
        < 3.0 => 0.70,      // Normal for most industries
        < 5.0 => 0.40,
        _ => 0.10,
    };

    private static double ScorePriceToSales(double ps) => ps switch
    {
        < 0 => 0.0,
        < 1.0 => 0.90,    // Below 1× sales — uncommon, often deep value
        < 2.0 => 1.0,     // Sweet spot for most traditional industries
        < 5.0 => 0.70,    // Acceptable growth premium
        < 10.0 => 0.40,   // Elevated — typical for tech / SaaS
        < 20.0 => 0.15,   // Very high — requires strong revenue growth
        _ => 0.05,
    };

    private static double ScoreReturnOnEquity(double roe) => roe switch
    {
        < 0 => 0.0,
        < 10 => 0.30,
        < 20 => 0.70,
        < 30 => 1.0,
        _ => 0.85,       // Very high ROE may reflect leverage or one-off items
    };

    private static double ScoreEpsGrowth(double growth) => growth switch
    {
        < -0.20 => 0.0,
        < 0.0 => 0.20,
        < 0.10 => 0.50,
        < 0.20 => 0.75,
        < 0.30 => 0.90,
        _ => 1.0,
    };

    private static double ScoreRevenueGrowth(double growth) => growth switch
    {
        < -0.10 => 0.0,
        < 0.0 => 0.10,
        < 0.05 => 0.40,
        < 0.10 => 0.65,
        < 0.20 => 0.85,
        _ => 1.0,
    };

    private static double ScoreAnalystUpside(double upside) => upside switch
    {
        < -0.20 => 0.0,
        < 0.0 => 0.10,
        < 0.10 => 0.50,
        < 0.20 => 0.75,
        _ => 1.0,
    };

    private static double ScoreEpsSurprise(double surprise) => surprise switch
    {
        < -1.0 => 0.0,
        < 0.0 => 0.30,
        < 0.25 => 0.60,
        < 0.50 => 0.80,
        _ => 1.0,
    };

    /// <summary>
    /// Dividend yield scoring curve.  Sweet spot is 2–6 %; very high yields are penalised
    /// because they often signal a stressed payout that will eventually be cut.
    /// </summary>
    private static double ScoreDividendYield(double yield) => yield switch
    {
        <= 0 => 0.0,
        < 0.01 => 0.10,
        < 0.02 => 0.50,
        < 0.04 => 0.90,     // Good income
        < 0.06 => 1.0,      // Ideal income territory
        < 0.08 => 0.70,     // Stretched — monitor payout ratio
        _ => 0.35,     // Very likely a yield trap
    };
}
