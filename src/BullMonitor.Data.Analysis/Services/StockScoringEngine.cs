using BullMonitor.Data.Abstractions.Entities;
using BullMonitor.Data.Abstractions.Models;
using BullMonitor.Data.Analysis.Configuration;
using BullMonitor.Data.Analysis.Models;

namespace BullMonitor.Data.Analysis.Services;

/// <summary>
/// Pure, stateless scoring logic.  All inputs are on a 0–1 scale before being passed to
/// <see cref="WeightedScore"/>, which re-normalises weights dynamically when data is missing
/// so the result is always a fair 0–100 regardless of provider coverage.
/// </summary>
internal static class StockScoringEngine
{
    internal static (StockScores Scores, decimal? RawPriceTarget, int AnalystCount) Compute(
        this StockAnalysisData data,
        StockAnalysisOptions options)
    {
        var z = data.LatestZacks;
        var tr = data.LatestTipRanks;
        var p = data.LatestPrice;
        var f = data.LatestFmp;
        var y = data.LatestYahoo;

        var analystConviction = ComputeAnalystConvictionScore(z, tr, f, y, options);

        // Short interest modifier — applied to conviction before the overall roll-up.
        analystConviction = ApplyShortInterestModifier(analystConviction, tr?.ShortInterestPercent, options);

        var momentum = ComputeMomentumScore(z, tr, p, data.RsRating, options);
        var fundamental = ComputeFundamentalScore(z, tr);
        var growth = ComputeGrowthScore(z, tr);
        var income = ComputeIncomeScore(z, tr);
        var sentiment = ComputeSentimentScore(tr);
        var aiInsight = ComputeAiInsightScore(tr);
        var insiderActivity = ComputeInsiderActivityScore(tr, options);
        var overall = ComputeOverallScore(analystConviction, momentum, fundamental, growth, sentiment, aiInsight, insiderActivity, options);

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
            overall = new ScoreResult(overall.Score * (1.0 - penalty), overall.Components);
        }

        var (expectedPrice, rawPriceTarget, analystCount) = ComputeExpectedPrice(data, options);

        var currentPrice = data.LatestPrice?.Close ?? data.LatestZacks?.Last;
        double? expectedUpsidePercentage = expectedPrice.HasValue && currentPrice.HasValue && currentPrice.Value > 0
            ? (double)((expectedPrice.Value - currentPrice.Value) / currentPrice.Value)
            : null;

        var scores = new StockScores
        {
            AnalystConvictionScore = analystConviction,
            MomentumScore = momentum,
            FundamentalScore = fundamental,
            GrowthScore = growth,
            IncomeScore = income,
            SentimentScore = sentiment,
            AiInsightScore = aiInsight,
            InsiderActivityScore = insiderActivity,
            OverallScore = overall,
            BuyAdvice = ComputeBuyAdvice(overall?.Score),
            ExpectedPrice = expectedPrice,
            ExpectedUpsidePercentage = expectedUpsidePercentage,
            RsRating = data.RsRating,
            DaysUntilEarnings = daysUntilEarnings,
            ShortInterestPercent = tr?.ShortInterestPercent,
        };

        return (scores, rawPriceTarget, analystCount);
    }

    // ── Analyst Conviction ────────────────────────────────────────────────────────
    // Sources: Zacks proprietary rank (0.25), TipRanks analyst consensus (0.50),
    //          FMP + Yahoo Wall Street consensus averaged (0.25 reinforcement).
    //
    // Key design decisions:
    //   • Sell signals are asymmetrically penalised (default 2×): analysts rarely publish
    //     outright sell recommendations, so any sell carries an outsized warning.
    //   • Coverage is discounted via sqrt(total / reference): a clean 3/1/0 reading from
    //     4 analysts is clearly less reliable than a 16/4/2 reading from 22 analysts.
    //   • The TipRanks calibrated label (60 %) anchors the blended score while the
    //     asymmetric ratio (40 %) shifts it according to the actual buy/sell distribution.

    private static ScoreResult? ComputeAnalystConvictionScore(
        ZacksRating? z, TipRanksRating? t, FmpRating? f, YahooRating? y,
        StockAnalysisOptions options)
    {
        // Zacks Rank 1 (Strong Buy) → 1.0, Rank 5 (Strong Sell) → 0.0
        double? zacksScore = z?.ZacksRank is byte rank
            ? (5.0 - rank) / 4.0
            : null;

        // TipRanks: calibrated consensus label anchors the conviction reading
        double? tipRanksScore = ConsensusLabelToScore(t?.AnalystConsensusLabel);

        // TipRanks: asymmetric buy/hold/sell ratio with coverage discount
        double? tipRanksConsensucs = ComputeAsymmetricAnalystScore(
            t?.AnalystBuyCount,
            t?.AnalystHoldCount,
            t?.AnalystSellCount,
            options);

        // Wall Street (FMP + Yahoo): same asymmetric formula, averaged when both present
        var wsValues = new List<double>(2);
        if (f is not null) { var r = AsymmetricBuyRatio(f.BuyCount, f.HoldCount, f.SellCount, options); if (r.HasValue) wsValues.Add(r.Value); }
        if (y is not null) { var r = AsymmetricBuyRatio(y.BuyCount, y.HoldCount, y.SellCount, options); if (r.HasValue) wsValues.Add(r.Value); }
        double? wallStreetScore = wsValues.Count > 0 ? wsValues.Average() : null;

        return WeightedScore(
            new("ZacksRank", "Zacks proprietary rank (1–5) normalised to 0–1", zacksScore, 0.25),
            new("ConsensusLabel", "TipRanks calibrated consensus label (Strong Buy … Strong Sell)", tipRanksScore, 0.25),
            new("AnalystRatio", "Asymmetric buy/hold/sell ratio with coverage discount", tipRanksConsensucs, 0.50),
            new("WallStreet", "Averaged FMP and Yahoo asymmetric analyst ratios", wallStreetScore, 0.25));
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
    /// The result is blended 60 % label / 40 % ratio when a calibrated TipRanks label is present.
    /// </para>
    /// </summary>
    private static double? ComputeAsymmetricAnalystScore(
        int? buy, int? hold, int? sell, StockAnalysisOptions options)
    {
        if (buy is null || hold is null || sell is null)
            return null; // no count data — fall back to label alone (no coverage discount)

        var total = buy.Value + hold.Value + sell.Value;
        if (total == 0) return null;

        // Numerator: buys count fully; holds count half (weakly bullish)
        // Denominator: sells are weighted by SellPenaltyFactor, expanding the denominator
        //   all-buy  → 1.0 | all-hold → 0.5 | all-sell → 0.0
        //   higher penalty → monotone lower score for any fixed sell count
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
    /// Uses the same formula as <see cref="ComputeAsymmetricAnalystScore"/>:
    /// <c>(buy + 0.5 × hold) / (buy + hold + SellPenaltyFactor × sell)</c>.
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
    // Applied to conviction after it is computed but before the overall roll-up,
    // so the penalty propagates through weighting naturally.
    //
    // Design:
    //   < 10 % float short  → no adjustment
    //   10–20 %             → −5 % of score  (mild bearish signal)
    //   20–30 %             → −15 % of score (notable short pressure)
    //   > 30 %              → hard cap at 40 (heavy short interest overrides analyst optimism)

    private static ScoreResult? ApplyShortInterestModifier(
        ScoreResult? conviction,
        decimal? shortInterestPercent,
        StockAnalysisOptions options)
    {
        if (conviction?.Score is null || shortInterestPercent is null)
            return conviction;

        var si = (double)shortInterestPercent.Value;

        if (si >= options.ShortInterestVeryHighThreshold)
        {
            var capped = Math.Min(conviction.Score.Value, 40.0);
            return new ScoreResult(capped, conviction.Components);
        }

        if (si >= options.ShortInterestHighThreshold)
            return new ScoreResult(conviction.Score.Value * (1.0 - 0.15), conviction.Components);

        if (si >= options.ShortInterestModerateThreshold)
            return new ScoreResult(conviction.Score.Value * (1.0 - 0.05), conviction.Components);

        return conviction;
    }

    // ── Momentum ──────────────────────────────────────────────────────────────────
    // Sources: RS Rating percentile (1.50), 12-month price momentum (0.35),
    //          position vs SMA 21/50/200 (0.30), TipRanks technical score (0.25),
    //          investor portfolio flows (0.25).
    //
    // RS weight 1.50 vs TipRanks sum ~1.15 ≈ 57/43 split when all signals are present.
    // WeightedScore re-normalises when RS is null, restoring full TipRanks-only behaviour.

    private static ScoreResult? ComputeMomentumScore(
        ZacksRating? z, TipRanksRating? t, StockPrice? p,
        double? rsRating, StockAnalysisOptions options)
    {
        // RS Rating (percentile 1–100) → 0–1
        double? rsScore = rsRating.HasValue ? (rsRating.Value - 1.0) / 99.0 : null;

        // TipRanks 12-month momentum stored as fraction (0.30 = 30%): clamp [−50 %, +50 %] → [0, 1]
        double? momentumScore = t?.TechnicalMomentum12M is double m12
            ? Math.Clamp(m12 + 0.5, 0.0, 1.0)
            : null;

        // Is the current price above each moving average?  1/3 credit per SMA beaten.
        double? smaScore = null;
        double? currentPrice = null;
        if (p?.Close is decimal pc) currentPrice = (double)pc;
        else if (z?.Last is decimal zl) currentPrice = (double)zl;

        if (currentPrice.HasValue && t is not null)
        {
            var points = 0;
            var count = 0;
            if (t.TechnicalSma21.HasValue)
            {
                count++;
                count++;
                if (currentPrice.Value > t.TechnicalSma21.Value)
                {
                    points++;
                    points++;
                }
            }
            if (t.TechnicalSma50.HasValue)
            {
                count++;
                count++;
                if (currentPrice.Value > t.TechnicalSma50.Value) points++;
                if (t.TechnicalSma21.HasValue && t.TechnicalSma21.Value > t.TechnicalSma50.Value) points++;
            }
            if (t.TechnicalSma200.HasValue)
            {
                count++;
                count++;
                if (currentPrice.Value > t.TechnicalSma200.Value) points++;
                if (t.TechnicalSma50.HasValue && t.TechnicalSma50.Value > t.TechnicalSma200.Value) points++;
            }
            if (count > 0) smaScore = (double)points / count;
        }

        // TipRanks Technical Score (0–100) → (0–1)
        double? technicalScore = t?.TechnicalScore is int ts
            ? ts / 100.0
            : null;

        // Investor portfolio allocation changes (fractions; e.g. 0.02 = +2 %).
        // Map ±5 % range to [0, 1]: −5 % → 0.0, neutral → 0.5, +5 % → 1.0.
        double? investor7dScore = t?.InvestorChange7Days is double c7
            ? Math.Clamp((c7 + 0.05) / 0.10, 0.0, 1.0)
            : null;

        double? investor30dScore = t?.InvestorChange30Days is double c30
            ? Math.Clamp((c30 + 0.05) / 0.10, 0.0, 1.0)
            : null;

        // Acceleration: positive when 7-day pace exceeds 30-day (investors buying at increasing rate).
        double? investorAccelScore = null;
        if (t?.InvestorChange7Days is double ac7 && t.InvestorChange30Days is double ac30)
        {
            var accel = ac7 - ac30;
            investorAccelScore = Math.Clamp((accel + 0.05) / 0.10, 0.0, 1.0);
        }

        return WeightedScore(
            new("RsRating", "Relative Strength percentile rank across the stock universe (1=weakest, 100=strongest)", rsScore, options.RsMomentumWeight),
            new("PriceMomentum12M", "12-month price return clamped to ±50 % mapped to 0–1", momentumScore, 0.35),
            new("SmaPosition", "Price vs SMA-21/50/200 with golden-cross bonus points", smaScore, 0.30),
            new("TechnicalScore", "TipRanks composite technical score 0–100", technicalScore, 0.25),
            new("InvestorChange7d", "Short-term (7-day) investor portfolio allocation change", investor7dScore, 0.10),
            new("InvestorChange30d", "Mid-term (30-day) investor portfolio allocation change", investor30dScore, 0.08),
            new("InvestorAcceleration", "Investor momentum acceleration: 7-day vs 30-day allocation delta", investorAccelScore, 0.07));
    }

    // ── Fundamental
    // Sources: P/E ratio (0.25), PEG ratio (0.20), P/B ratio (0.15),
    //          Return on Equity (0.20), TipRanks fundamental score (0.20).

    private static ScoreResult? ComputeFundamentalScore(ZacksRating? z, TipRanksRating? t)
    {
        // Prefer TipRanks trailing P/E; fall back to Zacks forward P/E
        var pe = t?.Pe ?? (z?.ForwardPeRatio is decimal fpe ? (double)fpe : (double?)null);
        double? peScore = pe.HasValue ? ScorePeRatio(pe.Value) : null;

        double? pegScore = t?.PegRatio is double peg ? ScorePegRatio(peg) : null;
        double? pbScore = t?.PriceToBook is double pb ? ScorePriceToBook(pb) : null;
        double? roeScore = t?.ReturnOnEquity is double roe ? ScoreReturnOnEquity(roe) : null;

        // TipRanks FundamentalScore (0–100, stored as double via EF int→double cast) → (0–1)
        double? tipFundScore = t?.FundamentalScore is double fs ? fs / 100.0 : null;

        return WeightedScore(
            new("PeRatio", "Price-to-earnings ratio scoring curve", peScore, 0.25),
            new("PegRatio", "Price/earnings-to-growth (PEG < 1 is the Peter Lynch sweet spot)", pegScore, 0.20),
            new("PriceToBook", "Price-to-book ratio (< 1 = trading below asset value)", pbScore, 0.15),
            new("ReturnOnEquity", "Return on equity % (20–30 % is peak)", roeScore, 0.20),
            new("TipRanksFundamental", "TipRanks proprietary fundamental score 0–100", tipFundScore, 0.20));
    }

    // ── Growth ────────────────────────────────────────────────────────────────────
    // Sources: Zacks rank revision momentum (0.20), forward EPS growth (0.25),
    //          revenue growth (0.20), analyst upside % (0.20), EPS surprise (0.15).
    //
    // Key design decision:
    //   ZacksRank is fundamentally an earnings estimate REVISION MOMENTUM signal —
    //   Rank 1 means analysts are actively raising estimates; Rank 3 means neutral.
    //   Anchoring growth to the rank prevents a stock from scoring 100 on growth
    //   when Zacks' holistic revision assessment is only neutral or negative.

    private static ScoreResult? ComputeGrowthScore(ZacksRating? z, TipRanksRating? t)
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

        return WeightedScore(
            new("ZacksRevisionMomentum", "Zacks rank as EPS estimate revision momentum signal", zacksRankScore, 0.20),
            new("EpsGrowth", "Forward EPS growth from current to next year estimate", epsGrowthScore, 0.25),
            new("RevenueGrowth", "Year-over-year revenue growth rate", revenueGrowthScore, 0.20),
            new("AnalystUpside", "Analyst consensus price target upside from current price", upsideScore, 0.20),
            new("EpsSurprise", "Latest EPS actual vs estimate surprise", surpriseScore, 0.15));
    }

    // ── Income ────────────────────────────────────────────────────────────────────
    // Sources: dividend yield curve (0.50), stability proxy (0.30), payout sustainability (0.20).
    // Excluded from OverallScore — kept as a separate signal for income investors.

    private static ScoreResult? ComputeIncomeScore(ZacksRating? z, TipRanksRating? t)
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

        return WeightedScore(
            new("DividendYield", "Annual dividend yield scoring curve (sweet spot 4–6 %)", yieldScore, 0.50),
            new("Stability", "Zacks rank stability and inverse price volatility combined", stabilityScore, 0.30),
            new("PayoutSustainability", "Trailing EPS positivity as dividend payout sustainability proxy", sustainScore, 0.20));
    }

    // ── Sentiment ─────────────────────────────────────────────────────────────────
    // Sources: TipRanks SmartScore (0.35), news sentiment (0.25),
    //          blogger signal (0.20), investor activity (0.20).

    private static ScoreResult? ComputeSentimentScore(TipRanksRating? t)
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

        return WeightedScore(
            new("SmartScore", "TipRanks SmartScore 1–10 mapped to 0–1", smartScore, 0.35),
            new("NewsSentiment", "News sentiment adjusted for buzz and blogger coverage confidence", newsScore, 0.25),
            new("BloggerSignal", "Positive blogger ratio scaled by blogger opinion count confidence", blogScore, 0.20),
            new("InvestorActivity", "TipRanks investor sentiment score 0–1", investorScore, 0.20));
    }

    /// <summary>
    /// Sliding-scale confidence multiplier based on the absolute count of blogger opinions
    /// (positive + negative).  Uses a concave square-root curve so each additional opinion
    /// matters more at low counts: 5→6 produces a larger jump than 15→18.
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
    // Sources: TipRanks AiScore (0.40) + AiFinancial / AiTechnical / AiValuation (0.20 each).

    private static ScoreResult? ComputeAiInsightScore(TipRanksRating? t)
    {
        if (t is null) return null;

        double? aiScore = t.AiScore is int ai ? ai / 100.0 : null;
        double? aiFinancial = t.AiFinancialScore is int aif ? aif / 100.0 : null;
        double? aiTechnical = t.AiTechnicalScore is int ait ? ait / 100.0 : null;
        double? aiValuation = t.AiValuationScore is int aiv ? aiv / 100.0 : null;

        return WeightedScore(
            new("AiScore", "TipRanks AI composite score 0–100 primary anchor", aiScore, 0.40),
            new("AiFinancial", "TipRanks AI financial health and earnings quality assessment", aiFinancial, 0.20),
            new("AiTechnical", "TipRanks AI price chart and momentum signal assessment", aiTechnical, 0.20),
            new("AiValuation", "TipRanks AI valuation vs peers and growth prospects assessment", aiValuation, 0.20));
    }

    // ── Insider Activity ──────────────────────────────────────────────────────────
    // Sources: asymmetric net-buyer ratio (0.55), cluster signal (0.45).
    //
    // Key design decisions:
    //   • Sells are penalised less than analyst sells (default 1.5×): insiders routinely
    //     sell for liquidity reasons (diversification, tax, options expiry) whereas buys
    //     are almost always discretionary signals of conviction.
    //   • Coverage is discounted via sqrt(total / InsiderCoverageReference): 1 transaction
    //     carries far less signal than 8+ transactions over 90 days.
    //   • Cluster signal rewards 3+ distinct insiders buying independently, which is a
    //     qualitatively stronger signal than a single insider making many purchases.

    private static ScoreResult? ComputeInsiderActivityScore(TipRanksRating? t, StockAnalysisOptions options)
    {
        if (t?.InsiderBuyCount3M is null && t?.InsiderSellCount3M is null) return null;

        var buys    = t.InsiderBuyCount3M     ?? 0;
        var sells   = t.InsiderSellCount3M    ?? 0;
        var buyers  = t.InsiderBuyersCount3M  ?? 0;
        var sellers = t.InsiderSellersCount3M ?? 0;
        var total   = buys + sells;

        if (total == 0) return null;

        // Asymmetric ratio: sellers penalised by InsiderSellPenaltyFactor (default 1.5)
        var effectiveTotal = (double)buyers + sellers * options.InsiderSellPenaltyFactor;
        var netBuyerRatio  = effectiveTotal > 0 ? (double)buyers / effectiveTotal : 0.5;

        // Coverage discount: sqrt(total / reference), clamped at 1.0
        var coverage = Math.Min(1.0, Math.Sqrt((double)total / options.InsiderCoverageReference));
        var netScore = netBuyerRatio * coverage;

        // Cluster signal: 3+ distinct insiders buying independently = strong conviction
        double clusterScore = buyers >= 3 ? 1.0 : buyers == 2 ? 0.7 : buyers == 1 ? 0.4 : 0.0;

        return WeightedScore(
            new("NetBuyerRatio", "Asymmetric ratio of insider buyers vs sellers, coverage-discounted", netScore,     0.55),
            new("ClusterSignal", "3+ distinct insiders buying in 90 days = 1.0; 2→0.7; 1→0.4; 0→0.0",  clusterScore, 0.45));
    }

    // ── Expected Price ────────────────────────────────────────────────────────
    // Each provider’s average is bell-curve blended with its own High/Low endpoints
    // (70 % centre, 15 % each tail) to reduce the pull of extreme individual estimates.
    // The blended targets are then weighted by analyst count and the result is pulled
    // toward the current price via a sqrt coverage discount — fewer analysts → more
    // pessimistic (closer to current price), more analysts → full confidence in target.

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

        // TipRanks: single consensus average — no High/Low available; same value for both paths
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
        // TipRanks analyst count is the most representative of live coverage.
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
    /// Applies a triangular bell-curve weight to a provider’s price target range:
    /// the consensus average receives 70 %, each tail endpoint 15 %.
    /// This reduces the distorting effect of a single very high or very low outlier estimate
    /// on the provider’s reported average.  When only the average is available it is returned
    /// unchanged; a single endpoint receives the full 15 % pull toward the centre.
    /// </summary>
    private static double BellCurveTarget(double avg, double? low, double? high) =>
        (low, high) switch
        {
            (null, null) => avg,
            (null, double h) => 0.85 * avg + 0.15 * h,
            (double l, null) => 0.85 * avg + 0.15 * l,
            (double l, double h) => 0.15 * l + 0.70 * avg + 0.15 * h,
        };

    // ── Overall ────────────────────────────────────────────────────────

    private static ScoreResult? ComputeOverallScore(
        ScoreResult? analystConviction,
        ScoreResult? momentum,
        ScoreResult? fundamental,
        ScoreResult? growth,
        ScoreResult? sentiment,
        ScoreResult? aiInsight,
        ScoreResult? insiderActivity,
        StockAnalysisOptions options) =>
        // Sub-scores are 0-100; divide by 100 so the weighted average is also 0-1
        // before WeightedScore re-multiplies by 100 to produce the final 0-100 result.
        WeightedScore(
            new("AnalystConviction", "Blended analyst buy/hold/sell conviction (Zacks + TipRanks + FMP/Yahoo)", analystConviction?.Score / 100.0, options.AnalystConvictionWeight),
            new("Momentum", "Technical price trend: 12M momentum, SMA positions, investor flow", momentum?.Score / 100.0, options.MomentumWeight),
            new("Fundamental", "Valuation quality: P/E, PEG, P/B, ROE", fundamental?.Score / 100.0, options.FundamentalWeight),
            new("Growth", "Forward earnings and revenue trajectory anchored by Zacks Rank", growth?.Score / 100.0, options.GrowthWeight),
            new("Sentiment", "Crowd intelligence: SmartScore, news, blogger, investor", sentiment?.Score / 100.0, options.SentimentWeight),
            new("AiInsight", "TipRanks AI-derived composite score", aiInsight?.Score / 100.0, options.AiInsightWeight),
            new("InsiderActivity", "Corporate insider net-buyer ratio and cluster signal, coverage-discounted", insiderActivity?.Score / 100.0, options.InsiderActivityWeight));

    private static string ComputeBuyAdvice(double? overall) => overall switch
    {
        null => "Unknown",
        < 30.0 => "Strong Sell",
        < 45.0 => "Sell",
        < 60.0 => "Hold",
        < 75.0 => "Buy",
        _ => "Strong Buy",
    };

    // ── Scoring tables ────────────────────────────────────────────────────────────

    private static double ScorePeRatio(double pe) => pe switch
    {
        < 0 => 0.0,        // Negative earnings
        < 5 => 0.30,       // Suspiciously cheap — possible value trap
        < 15 => 1.0,       // Classic deep-value territory
        < 25 => 0.75,      // Fair valuation
        < 35 => 0.45,      // Paying a growth premium
        < 50 => 0.20,
        _ => 0.05,         // Very expensive
    };

    private static double ScorePegRatio(double peg) => peg switch
    {
        < 0 => 0.0,        // Negative earnings or negative growth
        < 0.5 => 0.90,     // Potentially undervalued for growth
        < 1.0 => 1.0,      // Peter Lynch sweet spot: growth at a fair price
        < 2.0 => 0.60,
        < 3.0 => 0.30,
        _ => 0.05,
    };

    private static double ScorePriceToBook(double pb) => pb switch
    {
        < 0 => 0.0,
        < 1.0 => 0.90,     // Trading below book value
        < 3.0 => 0.70,     // Normal for most industries
        < 5.0 => 0.40,
        _ => 0.10,
    };

    private static double ScoreReturnOnEquity(double roe) => roe switch
    {
        < 0 => 0.0,
        < 10 => 0.30,
        < 20 => 0.70,
        < 30 => 1.0,
        _ => 0.85,         // Very high ROE may reflect leverage or one-off items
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
        < 0.04 => 0.90,    // Good income
        < 0.06 => 1.0,     // Ideal income territory
        < 0.08 => 0.70,    // Stretched — monitor payout ratio
        _ => 0.35,         // Very likely a yield trap
    };

    // ── Helpers ───────────────────────────────────────────────────────────────────

    /// <summary>
    /// Computes a weighted average of the provided <see cref="WeightedComponent"/> entries, applying a
    /// non-linear, weight-aware coverage penalty for missing (null) values.
    /// Returns a <see cref="ScoreResult"/> with the final 0–100 score and all declared components
    /// (null <see cref="WeightedComponent.Value"/> indicates missing data), or null when no values are present.
    /// <para>
    /// Penalty formula: <c>coverageMultiplier = 1 − (missingFraction)^1.5</c>, where
    /// <c>missingFraction = missingWeight / totalDeclaredWeight</c>.  The exponent &gt; 1 makes the
    /// penalty convex: each additional null inflicts more damage than the previous one.
    /// </para>
    /// </summary>
    private static ScoreResult? WeightedScore(params ReadOnlySpan<WeightedComponent> inputs)
    {
        var totalDeclaredWeight = 0.0;
        var coveredWeight = 0.0;
        var weightedSum = 0.0;
        var components = new List<WeightedComponent>(inputs.Length);

        foreach (var input in inputs)
        {
            totalDeclaredWeight += input.Weight;
            components.Add(input);
            if (input.Value.HasValue)
            {
                coveredWeight += input.Weight;
                weightedSum += input.Weight * input.Value.Value;
            }
        }

        if (coveredWeight < double.Epsilon) return null;

        var missingFraction = (totalDeclaredWeight - coveredWeight) / totalDeclaredWeight;
        var normalizedScore = weightedSum / coveredWeight;

        // Non-linear coverage penalty: each additional null adds more penalty than the previous one.
        // Weight-aware: a high-weight missing component penalises more than a low-weight one.
        var coverageMultiplier = 1.0 - Math.Pow(missingFraction, 1.5);
        var score = Math.Round(normalizedScore * coverageMultiplier * 100.0, 1);

        return new ScoreResult(score, components);
    }

    /// <summary>
    /// Maps TipRanks' calibrated consensus label directly to a 0–1 score.
    /// The label is a 5-point scale already accounting for the buy/hold/sell distribution,
    /// so it is a more stable signal than the raw ratio alone.
    /// </summary>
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
}
