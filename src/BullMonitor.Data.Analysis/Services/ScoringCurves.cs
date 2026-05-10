namespace BullMonitor.Data.Analysis.Services;

/// <summary>
/// Pure, stateless scoring curves and label mappings for <see cref="StockScoringEngine"/>.
/// All methods are switch expressions with no external dependencies — independently testable.
/// </summary>
internal static class ScoringCurves
{
    /// <summary>Maps machine-friendly leaf names to human-readable display labels.</summary>
    internal static readonly Dictionary<string, string> LeafLabels = new()
    {
        // ── Ring engine leaf labels ───────────────────────────────────────────────
        ["Rsi"]                      = "RSI (14)",
        ["MultiFrameReturn"]         = "Multi-Frame Return",
        ["SmaAlignment"]             = "SMA Alignment",
        ["RelativeVolume"]           = "Relative Volume",
        ["InstitutionalOwnership"]   = "Institutional Ownership",
        ["RevenueCagr5Y"]            = "Revenue CAGR (5Y)",
        ["EpsCagr5Y"]                = "EPS CAGR (5Y)",
        ["NetMargin"]                = "Net Margin",
        ["FcfMargin"]                = "FCF Margin",
        ["DebtTrend"]                = "Debt Trend",
        ["CurrentRatio"]             = "Current Ratio",
        ["EarningsQuality"]          = "Earnings Quality",
        ["FcfTrend"]                 = "FCF Trend",
        ["RdIntensity"]              = "R&D Intensity",
        ["PiotroskiSignal"]          = "Piotroski F-Score",
        ["52WHighProximity"]         = "52W High Proximity",
        ["FundamentalScore"]         = "Fundamental Score",
        ["ZacksRevision"]            = "Zacks Revision",
        ["InvestorFlow"]             = "Investor Flow",
        ["ShortInterest"]            = "Short Interest",
        ["ZacksRankImprovement"]     = "Zacks Rank Improvement",
        ["PtRevisionBurst14D"]       = "PT Revision Burst (14D)",
        ["ConsensusDrift90D"]        = "Consensus Drift (90D)",
        ["TechnicalBreakout"]        = "Technical Breakout",
        ["ScoreVelocity20D"]         = "Score Velocity (20D)",
        ["InvestorFlowAcceleration"] = "Investor Flow Acceleration",
        ["SmartScoreChange"]         = "SmartScore Change",
        ["NewsSentiment"]            = "News Sentiment",
        ["BloggerSentiment"]         = "Blogger Sentiment",
        ["SmartScoreLevel"]          = "SmartScore Level",
        ["ZacksRankLevel"]           = "Zacks Rank Level",
        ["EpsEstimateRevision"]      = "EPS Estimate Revision",
        ["GrossMarginTrend"]         = "Gross Margin Trend",
        ["InterestCoverage"]         = "Interest Coverage",
        ["SbcAdjustedFcfMargin"]     = "SBC-Adj FCF Margin",
        ["DilutionRate"]             = "Dilution Rate",
        ["SgaLeverage"]              = "SGA Leverage",
        ["NetMarginTrend"]           = "Net Margin Trend (Q)",
        ["RevenueAcceleration"]      = "Revenue Acceleration (Q)",
        ["RoeTrend"]                 = "ROE Trend (Q)",
        ["BestAnalystRatio"]         = "Top Analyst Ratio",
        ["DualBeatPattern"]          = "Dual Beat Pattern",
        ["RevisionBreadth"]          = "Revision Breadth (30D)",
        ["EpsCurveTrajectory"]       = "EPS Curve Trajectory",
        ["EpsCurveSmoothness"]       = "EPS Curve Smoothness",
        ["EpsYoYGrowth"]             = "EPS YoY Growth",
        ["EpsCurveBeatConvergence"]  = "EPS Curve × Beat",
        ["RevenueEpsDivergence"]     = "Revenue-EPS Divergence",
        // ── Legacy leaf labels ────────────────────────────────────────────────────
        ["ConsensusLabel"]        = "Consensus Label",
        ["AnalystRatio"]          = "Analyst Ratio",
        ["WallStreet"]            = "Wall Street",
        ["RsRating"]              = "RS Rating",
        ["SmaPosition"]           = "SMA Alignment",      // kept for legacy tests
        ["TrendAlignment"]        = "Trend Alignment",
        ["FiftyTwoWeekRange"]     = "52W Range",           // kept for legacy tests
        ["TechnicalScore"]        = "Technical Score",
        ["Momentum12M"]           = "12M Momentum",
        ["SmartMoneyFlow"]        = "Smart Money Flow",
        ["InvestorChange7d"]      = "Investor 7d",         // kept for legacy tests
        ["InvestorChange30d"]     = "Investor 30d",        // kept for legacy tests
        ["InvestorAcceleration"]  = "Acceleration",        // kept for legacy tests
        ["PeRatio"]               = "P/E Ratio",
        ["PegRatio"]              = "PEG Ratio",
        ["PriceToBook"]           = "Price / Book",
        ["PriceToSales"]          = "Price / Sales",
        ["ReturnOnEquity"]        = "Return on Equity",
        ["TipRanksFundamental"]   = "TipRanks Fundamental",
        ["ZacksRevisionMomentum"] = "EPS Revision Momentum",
        ["EpsGrowth"]             = "EPS Growth",
        ["RevenueGrowth"]         = "Revenue Growth",
        ["AnalystUpside"]         = "Analyst Upside",
        ["EpsSurprise"]           = "EPS Surprise",
        ["DividendYield"]         = "Dividend Yield",
        ["Stability"]             = "Stability",
        ["PayoutSustainability"]  = "Payout Sustainability",
        ["SmartScore"]            = "SmartScore",
        ["NewsSentiment"]         = "News Sentiment",
        ["BloggerSignal"]         = "Blogger Signal",
        ["InvestorActivity"]      = "Investor Activity",
        ["AiScore"]               = "AI Score",
        ["AiFinancial"]           = "AI Financial",
        ["AiTechnical"]           = "AI Technical",
        ["AiValuation"]           = "AI Valuation",
        ["AiEarningsCall"]        = "AI Earnings Call",
        ["NetBuyerRatio"]          = "Net Buyer Ratio",
        ["ClusterSignal"]          = "Cluster Signal",
        ["InsiderSizeSignal"]      = "Insider Size Signal",
        ["InsiderBuySignal"]       = "Insider Buy Signal",
        ["QualityConsensus"]       = "Quality-Weighted Consensus",
        ["ConsensusTrajectory"]    = "Consensus Trajectory",
        ["TechnicalIndicatorConsensus"] = "Indicator Consensus",
        ["MacdMomentum"]           = "MACD Momentum",
        ["BollingerPosition"]      = "Bollinger Position",
        ["BetaRisk"]               = "Beta Risk",
        ["VolatilityRegime"]       = "Volatility Regime",
        ["SecularTrend"]           = "Secular Trend (12M)",
        ["RecencyFlow"]            = "Recency Flow",
        ["EpsBeatStreak"]          = "EPS Beat Streak",
        ["RevenueBeatStreak"]      = "Revenue Beat Streak",
        ["PtRevisionVelocity"]     = "PT Revision Velocity",
        ["HedgeFundAccumulation"]  = "Hedge Fund Accumulation",
        ["OptionsSentiment"]       = "Options Sentiment",
        ["ShortVolumeTrend"]       = "Short Volume Trend",
        ["ShortInterestLevel"]     = "Short Interest Level",
        ["ShortInterestTrend"]     = "Short Interest Trend",
        ["DaysToCover"]            = "Days to Cover",
        ["PriceFCF"]               = "Price / FCF",
        ["PayoutSustainability"]   = "Payout Sustainability",
        ["QualityMargins"]         = "Quality Margins",
        ["IndicatorConsensus"]     = "Indicator Consensus",
        ["ConsensusDrift"]         = "Consensus Drift",
        ["EpsSurpriseAcceleration"]= "Surprise Acceleration",
        ["RevenueSurpriseAccel"]   = "Revenue Surprise Trend",
        ["EpsGrowthAcceleration"]  = "EPS Growth Acceleration",
        ["PtRevisionBurst"]        = "PT Revision Burst",
    };

    /// <summary>Maps TipRanks' calibrated consensus label to a 0–1 score.</summary>
    internal static double? ConsensusLabel(string? label) =>
        label?.Trim().ToLowerInvariant() switch
        {
            "strong buy"        => 1.00,
            "moderate buy"      => 0.75,
            "buy"               => 0.80,
            "hold" or "neutral" => 0.50,
            "moderate sell"     => 0.25,
            "sell"              => 0.20,
            "strong sell"       => 0.05,
            _                   => null,
        };

    internal static double PeRatio(double pe)
    {
        if (pe < 0) return 0.03;  // loss-making year: bad but distinguishable from 'no data' (null)
        // Peak at PE=15 (classic deep-value); rises from 0.10 at pe=0, declines after pe=15.
        return PiecewiseLinear(pe,
            (0,   0.10),
            (5,   0.30),
            (15,  1.00),
            (25,  0.75),
            (35,  0.45),
            (50,  0.30),
            (75,  0.15),
            (100, 0.05));
    }

    internal static double PegRatio(double peg)
    {
        if (peg < 0) return 0.05;  // negative PEG (losses or negative growth) — uninterpretable, not catastrophic
        // Peter Lynch sweet spot at PEG=1.0; penalises expensive growth above 3×.
        return PiecewiseLinear(peg,
            (0.0, 0.10),
            (0.5, 0.90),
            (1.0, 1.00),
            (2.0, 0.60),
            (3.0, 0.30),
            (5.0, 0.05));
    }

    internal static double PriceToBook(double pb)
    {
        if (pb < 0) return 0.0;
        return PiecewiseLinear(pb,
            (0,    0.10),
            (1.0,  0.90),
            (3.0,  0.70),
            (5.0,  0.40),
            (10.0, 0.10));
    }

    internal static double PriceToSales(double ps)
    {
        if (ps < 0) return 0.0;
        // Sweet spot 1–2×; SaaS/AI-cycle names tolerated up to 40×.
        return PiecewiseLinear(ps,
            (0,    0.20),
            (1.0,  0.90),
            (2.0,  1.00),
            (5.0,  0.70),
            (10.0, 0.40),
            (20.0, 0.20),
            (40.0, 0.10));
    }

    internal static double ReturnOnEquity(double roe) =>
        // Peak 30–50 % for quality compounders; extreme ROE (>150 %) often leverage-driven.
        // Negative ROE is penalised but not hard-floored: −5 % (break-even miss) ≠ −50 % (distressed).
        PiecewiseLinear(roe,
            (-50,  0.00),  // deeply loss-making — extreme structural problem
            (-20,  0.02),
            ( -5,  0.04),
            (  0,  0.06),  // break-even: barely profitable, not zero
            ( 10,  0.30),
            ( 20,  0.65),
            ( 30,  0.85),
            ( 50,  1.00),
            (100,  0.90),
            (150,  0.70));

    internal static double EpsGrowth(double growth) =>
        // Hard floor removed: −25 % EPS CAGR (cyclical trough) ≠ −80 % (structural collapse).
        PiecewiseLinear(growth,
            (-0.80, 0.00),  // catastrophic multi-year EPS collapse
            (-0.40, 0.02),
            (-0.20, 0.04),
            (-0.05, 0.10),
            ( 0.00, 0.25),
            ( 0.10, 0.45),
            ( 0.20, 0.65),
            ( 0.30, 0.80),
            ( 0.50, 0.92),
            ( 1.00, 1.00));

    internal static double RevenueGrowth(double growth) =>
        // Hard floor removed: −5 % revenue dip (commodity cycle) ≠ −40 % (structural decline).
        PiecewiseLinear(growth,
            (-0.40, 0.00),  // severe sustained revenue contraction
            (-0.20, 0.02),
            (-0.10, 0.04),
            (-0.05, 0.07),
            ( 0.00, 0.15),
            ( 0.05, 0.35),
            ( 0.10, 0.55),
            ( 0.20, 0.75),
            ( 0.30, 0.90),
            ( 0.50, 1.00));

    internal static double AnalystUpside(double upside)
    {
        if (upside < -0.20) return 0.0;
        return PiecewiseLinear(upside,
            (-0.20, 0.00),
            (-0.10, 0.05),
            ( 0.00, 0.15),
            ( 0.05, 0.30),
            ( 0.10, 0.50),
            ( 0.20, 0.70),
            ( 0.30, 1.00));
    }

    internal static double EpsSurprise(double surprise)
    {
        // surprise is stored as a percentage (e.g. 12.5 = 12.5% beat), not a fraction.
        if (surprise < -100.0) return 0.0;
        return PiecewiseLinear(surprise,
            (-100.0, 0.00),
            ( -25.0, 0.10),
            (   0.0, 0.25),
            (   5.0, 0.40),
            (  15.0, 0.60),
            (  50.0, 1.00));
    }

    /// <summary>
    /// Consecutive EPS beat streak scoring curve.
    /// 0 = never beat or missed last quarter; 5+ = exceptional consistent execution.
    /// </summary>
    internal static double EpsBeatStreak(int streak) => streak switch
    {
        <= 0 => 0.0,
        1    => 0.35,
        2    => 0.60,
        3    => 0.80,
        4    => 0.95,
        _    => 1.0,  // 5+ consecutive beats
    };

    /// <summary>
    /// Price-target revision velocity curve.
    /// Input is the quality-weighted signed composite from <c>ComputePtRevisionScore</c>,
    /// normalised to [0, 1] where 0.5 = net neutral, &gt;0.5 = net raises, &lt;0.5 = net cuts.
    /// Anchor points match the old step boundaries; PiecewiseLinear gives proportional credit
    /// between them so a composite of 0.62 scores higher than 0.56 rather than both returning 0.70.
    /// Approximate mapping back to percentage change:
    ///   0.75 ≈ avg raise of +18 % | 0.65 ≈ +9 % | 0.50 = 0 % | 0.35 ≈ −9 % | 0.25 ≈ −18 %.
    /// </summary>
    internal static double PtRevisionVelocity(double weightedComposite) =>
        PiecewiseLinear(weightedComposite,
            (0.00, 0.02),   // strong cuts floor
            (0.25, 0.20),   // avg cuts
            (0.35, 0.35),   // mild net negative
            (0.45, 0.55),   // approximately neutral
            (0.55, 0.70),   // mild net positive
            (0.65, 0.85),   // solid raises
            (0.75, 1.00),   // strong consensus raises
            (1.00, 1.00));

    /// <summary>
    /// Hedge-fund share accumulation score.  Input is the quarterly
    /// <c>SharesChange / TotalShares</c> (e.g. 0.05 = +5 %).
    /// Anchor points match the old step boundaries; PiecewiseLinear gives proportional credit
    /// so +3 % accumulation scores meaningfully higher than +2 % instead of the same 0.85.
    /// </summary>
    internal static double HedgeFundAccumulation(double changeFraction) =>
        PiecewiseLinear(changeFraction,
            (-0.10, 0.02),  // strong distribution floor
            (-0.02, 0.20),  // distribution
            (-0.005, 0.35), // mild distribution
            ( 0.00, 0.50),  // neutral
            ( 0.005, 0.70), // slight accumulation
            ( 0.02, 0.85),  // solid accumulation
            ( 0.05, 1.00)); // strong conviction buying

    /// <summary>
    /// Put/call ratio scoring curve.  Lower ratio = more calls than puts = bullish.
    /// Input is the average PCR over recent trading days.
    /// Anchor points match the old step boundaries; PiecewiseLinear gives proportional credit
    /// so PCR 0.70 (moderately bullish) scores higher than PCR 0.79 instead of identical.
    /// </summary>
    internal static double PutCallRatio(double pcr) =>
        PiecewiseLinear(pcr,
            (0.0, 1.00),   // PCR at zero — all calls, maximally bullish
            (0.6, 1.00),   // strongly bullish options positioning
            (0.8, 0.85),
            (1.0, 0.65),   // slightly bullish to neutral
            (1.2, 0.45),
            (1.5, 0.25),
            (2.5, 0.05));  // heavily bearish options skew

    /// <summary>
    /// Dividend yield scoring curve. Sweet spot is 4–6 %; very high yields are penalised
    /// because they often signal a stressed payout that will eventually be cut.
    /// </summary>
    /// <summary>
    /// Maps the TipRanks 12-month technical momentum value to a [0, 1] score.
    /// The value may be a return fraction (0.25 = +25 %) or a percentage (25.0 = +25 %);
    /// values with absolute magnitude &gt; 2.0 are treated as percentages and normalised.
    /// Curve rewards sustained positive returns; penalises meaningful drawdowns.
    /// </summary>
    internal static double Momentum12M(double momentum)
    {
        // Normalise: absolute values > 2 are assumed to be percentage-form (e.g. 25.0 % → 0.25).
        var m = Math.Abs(momentum) > 2.0 ? momentum / 100.0 : momentum;
        // Anchor points match the old step boundaries; PiecewiseLinear gives proportional credit
        // so a +30 % return scores meaningfully higher than +26 % instead of both returning 0.78.
        return PiecewiseLinear(m,
            (-1.00, 0.00),  // catastrophic drawdown floor
            (-0.25, 0.08),
            (-0.10, 0.18),
            ( 0.00, 0.32),  // flat
            ( 0.05, 0.48),  // barely positive — market-lagging
            ( 0.15, 0.64),
            ( 0.25, 0.78),
            ( 0.40, 0.90),
            ( 0.60, 1.00)); // exceptional 12M return
    }

    internal static double DividendYield(double yield)
    {
        if (yield <= 0) return 0.0;
        // Anchor points match the old step boundaries; PiecewiseLinear gives proportional credit
        // so a 2.5 % yield scores between "decent" (0.50) and "good" (0.90) rather than always 0.90.
        return PiecewiseLinear(yield,
            (0.00, 0.00),
            (0.01, 0.10),
            (0.02, 0.50),
            (0.04, 0.90),  // good income
            (0.06, 1.00),  // ideal income territory
            (0.08, 0.70),  // stretched — monitor payout ratio
            (0.12, 0.35),
            (0.15, 0.10)); // very likely a yield trap
    }

    // ── Shared interpolation utility ──────────────────────────────────────────────

    /// <summary>
    /// Maps net insider purchase value as a fraction of market cap to a 0–1 score.
    /// Positive fraction = net buyers; negative = net sellers.
    /// A CEO buying 0.1 % of market cap is meaningful; 0.001 % is noise.
    /// Deliberately asymmetric: sell signals are softer than buy signals because
    /// insiders sell for many non-negative reasons (diversification, tax, estate planning).
    /// </summary>
    /// <summary>
    /// Price-to-free-cash-flow ratio scoring curve.
    /// P/FCF &lt; 15 = exceptional; sweet spot 15–25; expensive above 35.
    /// Returns 0 for negative FCF (ratio &lt; 0).
    /// </summary>
    internal static double PriceFCF(double pFcf)
    {
        if (pFcf < 0) return 0.0;
        return PiecewiseLinear(pFcf,
            (0,    0.10),
            (10,   0.95),
            (15,   1.00),
            (20,   0.85),
            (25,   0.70),
            (35,   0.40),
            (50,   0.15),
            (80,   0.05));
    }

    /// <summary>
    /// Payout ratio curve. Input is percentage (e.g. 67.9 for 67.9 %).
    /// Sweet spot 20–50 %: growth reinvestment + reliable income.
    /// Above 80 % elevated risk; above 100 % unsustainable.
    /// </summary>
    internal static double PayoutRatio(double payoutPct)
    {
        if (payoutPct < 0) return 0.0;
        return PiecewiseLinear(payoutPct,
            (0,   0.30),   // no dividend — income perspective only
            (10,  0.55),
            (20,  0.80),
            (35,  1.00),   // ideal
            (50,  0.90),
            (65,  0.75),
            (80,  0.50),
            (100, 0.20),
            (120, 0.05));
    }

    /// <summary>
    /// Net profit margin scoring curve. Input is a fraction (e.g. 0.15 = 15 %).
    /// High margins indicate pricing power and operational efficiency.
    /// </summary>
    internal static double NetMargin(double margin) =>
        // Negative margin is penalised but not hard-floored: −2 % (near break-even) ≠ −30 % (chronic losses).
        PiecewiseLinear(margin,
            (-0.30, 0.00),  // severe chronic losses
            (-0.10, 0.02),
            (-0.02, 0.04),
            ( 0.00, 0.05),
            ( 0.05, 0.30),
            ( 0.10, 0.55),
            ( 0.15, 0.75),
            ( 0.20, 0.90),
            ( 0.30, 1.00));

    /// <summary>
    /// Gross profit margin scoring curve. Input is a fraction.
    /// Useful for comparing capital-light vs capital-intensive businesses.
    /// </summary>
    internal static double GrossMargin(double margin) =>
        // Negative gross margin = selling below cost of goods — severe but still graded vs extreme.
        PiecewiseLinear(margin,
            (-0.20, 0.00),  // selling far below cost — structural distress
            (-0.05, 0.02),
            ( 0.00, 0.05),
            ( 0.20, 0.30),
            ( 0.40, 0.65),
            ( 0.60, 0.90),
            ( 0.70, 1.00),
            ( 1.00, 1.00));

    /// <summary>
    /// Return on assets scoring curve. Input is a fraction (e.g. 0.08 = 8 %).
    /// Peak at 10–15 %: efficient asset utilisation.
    /// </summary>
    internal static double ReturnOnAssets(double roa) =>
        PiecewiseLinear(roa,
            (-0.15, 0.00),  // deeply negative ROA — assets destroying value
            (-0.03, 0.02),
            ( 0.00, 0.05),
            ( 0.03, 0.25),
            ( 0.07, 0.55),
            ( 0.10, 0.80),
            ( 0.15, 1.00),
            ( 0.25, 1.00));

    internal static double InsiderSizeSignal(double fraction) =>
        PiecewiseLinear(fraction,
            (-0.005, 0.10),   // very heavy net selling vs float → strong bearish signal
            (-0.002, 0.25),
            (-0.001, 0.35),
            ( 0.000, 0.50),   // neutral: no net activity
            ( 0.001, 0.70),
            ( 0.002, 0.85),
            ( 0.003, 0.92),
            ( 0.005, 1.00));  // very heavy net buying vs float → strong bullish signal

    /// <summary>
    /// Quality-weighted insider buy ratio → 0–1 score.
    /// Input: weighted buy volume / (weighted buy + sell volume). 0.5 = balanced.
    /// Buys are weighted by ActionType (informative > uninformative), InsiderRole
    /// (Officer > Director > 10% Owner), and recency (45d halflife).
    /// Asymmetric: sells penalised less because insiders sell for many benign reasons.
    /// </summary>
    internal static double InsiderBuySignal(double buyRatio) =>
        PiecewiseLinear(buyRatio,
            (0.00, 0.05),   // all weighted selling — strong bearish
            (0.15, 0.15),
            (0.30, 0.30),
            (0.50, 0.50),   // balanced — neutral
            (0.60, 0.65),   // mild buy tilt — moderately bullish
            (0.70, 0.78),
            (0.80, 0.88),   // strong buy dominance
            (0.90, 0.95),
            (1.00, 1.00));  // 100% buying — maximum bullish signal

    /// <summary>
    /// Quality-weighted analyst buy ratio → 0–1 score.
    /// Input: sum of quality-weighted Buy ratings / sum of all quality-weighted ratings.
    /// Quality = AnalystSuccessRate × RankMultiplier. Higher-quality analysts count more.
    /// Asymmetric: rewarding quality-Buy consensus more than penalising quality-Sell,
    /// because Sell ratings are rarer and noisier.
    /// </summary>
    internal static double QualityWeightedConsensus(double qualityBuyRatio) =>
        PiecewiseLinear(qualityBuyRatio,
            (0.00, 0.02),   // unanimous quality Sell — extremely bearish
            (0.20, 0.12),
            (0.35, 0.25),
            (0.50, 0.42),   // split consensus — slightly below neutral
            (0.60, 0.55),
            (0.70, 0.68),
            (0.80, 0.82),   // strong quality-Buy consensus
            (0.90, 0.93),
            (1.00, 1.00));  // unanimous quality Buy

    /// <summary>
    /// OLS slope of consensus buy-ratio from weekly/biweekly ConsensusSnapshots.
    /// Positive slope = analysts upgrading over time. Negative = downgrade trend.
    /// Slope is per-snapshot (roughly biweekly), so +0.02/snapshot ≈ +1% buy-ratio shift per 2 weeks.
    /// </summary>
    internal static double ConsensusTrajectory(double slopePerSnapshot) =>
        PiecewiseLinear(slopePerSnapshot,
            (-0.04, 0.05),  // rapid consensus deterioration
            (-0.02, 0.18),
            (-0.01, 0.30),
            ( 0.00, 0.45),  // flat consensus — slightly below neutral
            ( 0.005, 0.55),
            ( 0.01, 0.65),  // mild improvement
            ( 0.02, 0.80),
            ( 0.03, 0.92),  // strong consensus improvement
            ( 0.05, 1.00)); // rapid consensus strengthening

    // ── E-02: Technical Confirmation curves ──────────────────────────────────────

    /// <summary>
    /// Technical indicator consensus: Buy ratio from TipRanks ~10 technical indicators.
    /// 80%+ Buy = strong confirmation. 50% = mixed signals. 20%- = bearish indicators.
    /// </summary>
    internal static double TechnicalIndicatorConsensus(double buyRatio) =>
        PiecewiseLinear(buyRatio,
            (0.00, 0.05),   // all indicators bearish
            (0.20, 0.15),
            (0.35, 0.30),
            (0.50, 0.48),   // mixed — slightly below neutral
            (0.60, 0.60),
            (0.70, 0.72),
            (0.80, 0.85),   // strong confirmation
            (0.90, 0.95),
            (1.00, 1.00));  // unanimous bullish

    /// <summary>
    /// MACD momentum: distance of MACD line above signal line.
    /// Positive = bullish (MACD above signal). Negative = bearish.
    /// The distance is price-denominated so absolute values vary widely;
    /// we use a sigmoid shape centred at 0.
    /// </summary>
    internal static double MacdMomentum(double distance) =>
        1.0 / (1.0 + Math.Exp(-8.0 * distance)); // Sigmoid: 0 → 0.50, +0.25 → 0.88, -0.25 → 0.12

    /// <summary>
    /// Bollinger position: (Price − Lower) / (Upper − Lower).
    /// 0 = at lower band, 0.5 = middle (SMA), 1.0 = at upper band.
    /// For Timing: near lower in uptrend = pullback opportunity (good entry).
    /// Above upper = overextended (risky entry).
    /// Score is inverted from naive expectation: 0.2–0.5 is the sweet zone for new entries.
    /// </summary>
    internal static double BollingerPosition(double position) =>
        PiecewiseLinear(position,
            (-0.10, 0.15),  // below lower band — breakdown, not pullback
            ( 0.00, 0.25),  // at lower band — could be pullback or breakdown
            ( 0.15, 0.65),  // just above lower — pullback entry zone
            ( 0.30, 0.85),  // ideal entry zone — bouncing from support
            ( 0.50, 0.75),  // middle — neutral, at SMA
            ( 0.70, 0.55),  // approaching upper — getting extended
            ( 0.85, 0.35),  // near upper — overextended for new entry
            ( 1.00, 0.20),  // at upper band — probably too late
            ( 1.10, 0.10)); // above upper — breakout or overextension

    // ── E-02: Environment enrichment curves ──────────────────────────────────────

    /// <summary>
    /// Beta risk: sweet zone 0.7–1.3 (market-like sensitivity). Two-tailed:
    /// too low (&lt;0.3) = illiquid/defensive (won't participate in rallies),
    /// too high (&gt;2.5) = speculative volatility (shakeout risk before thesis plays out).
    /// </summary>
    internal static double BetaRisk(double beta) =>
        PiecewiseLinear(beta,
            (-0.50, 0.20),  // negative beta — contrarian, unusual
            ( 0.00, 0.30),  // zero beta — bond-like, won't move
            ( 0.30, 0.45),  // very low — defensive
            ( 0.50, 0.60),  // low — quality but slow
            ( 0.70, 0.85),  // entering sweet zone
            ( 1.00, 1.00),  // market beta — ideal
            ( 1.30, 0.90),  // slightly above market — fine
            ( 1.60, 0.70),  // elevated
            ( 2.00, 0.50),  // high — momentum play
            ( 2.50, 0.30),  // very high — speculative
            ( 3.00, 0.15)); // extreme — options-like risk

    /// <summary>
    /// Volatility regime: ATR14 / Price (normalised daily volatility).
    /// Low ratio = calm market environment (supportive for holding positions).
    /// High ratio = choppy (risk of stop-loss triggers before thesis plays out).
    /// Typical values: 0.01 (1% daily) = calm, 0.03 (3%) = moderate, 0.06+ = volatile.
    /// </summary>
    internal static double VolatilityRegime(double atrPriceRatio) =>
        PiecewiseLinear(atrPriceRatio,
            (0.005, 1.00),  // very calm — ideal
            (0.010, 0.92),  // calm — normal large-cap
            (0.015, 0.82),  // typical
            (0.020, 0.70),  // moderate volatility
            (0.030, 0.50),  // elevated — mid-cap typical
            (0.050, 0.25),  // high — small-cap or event-driven
            (0.080, 0.10),  // extreme — penny stock / crisis
            (0.100, 0.05)); // crisis-level volatility

    /// <summary>
    /// Secular trend: 12-month (PerfYear) return as a long-term trend anchor.
    /// Positive 12M return = secular uptrend intact (wind at your back).
    /// Negative = long-term downtrend (headwind). Distinct from MultiFrameReturn (1M/3M/6M).
    /// </summary>
    internal static double SecularTrend(double perfYear) =>
        PiecewiseLinear(perfYear,
            (-0.50, 0.02),  // halved in a year — severe bear
            (-0.30, 0.10),
            (-0.15, 0.22),
            (-0.05, 0.35),
            ( 0.00, 0.45),  // flat — slightly below neutral
            ( 0.05, 0.55),
            ( 0.10, 0.65),  // mild uptrend
            ( 0.20, 0.78),
            ( 0.30, 0.88),  // solid uptrend
            ( 0.50, 0.95),
            ( 1.00, 1.00)); // doubled in a year

    /// <summary>
    /// OLS slope of consecutive EPS or revenue surprise percentages (e.g. 0.05 = +5 %).
    /// Positive slope = analyst estimates are being beaten by an increasing margin over time
    /// (estimate reset cycle in progress). Negative = beats are shrinking or misses accelerating.
    /// Curve is centred at 0.50 (flat trend); strong acceleration (slope ≥ 0.10 per quarter)
    /// maps to 1.00; sharp deceleration (≤ −0.15) maps to 0.05.
    /// </summary>
    internal static double SurpriseAcceleration(double slope) =>
        PiecewiseLinear(slope,
            (-0.15, 0.05),  // sharply decelerating surprises
            (-0.05, 0.25),
            (-0.02, 0.40),
            ( 0.00, 0.50),  // flat trend
            ( 0.02, 0.60),
            ( 0.05, 0.75),
            ( 0.10, 0.90),
            ( 0.15, 1.00)); // strongly accelerating positive surprises

    /// <summary>
    /// OLS slope of year-over-year EPS growth rates across the last 4 reported quarters.
    /// Positive slope = EPS growth is accelerating (O'Neil "A" criterion).
    /// Centred at 0.50 (steady growth); a slope of ≥0.10 per quarter maps to 1.00.
    /// </summary>
    internal static double GrowthAcceleration(double slope) =>
        PiecewiseLinear(slope,
            (-0.30, 0.05),  // sharply decelerating earnings growth
            (-0.10, 0.20),
            (-0.03, 0.38),
            ( 0.00, 0.50),  // steady, non-accelerating growth
            ( 0.03, 0.62),
            ( 0.07, 0.78),
            ( 0.10, 0.90),
            ( 0.20, 1.00)); // strongly accelerating EPS growth rate

    /// <summary>
    /// Buy-ratio drift: change in the fraction of buy recommendations over a ~90-day window.
    /// Positive delta = consensus is strengthening (more analysts becoming bullish).
    /// Centred at 0.50 (stable consensus); a +0.15 improvement maps to 0.90+.
    /// </summary>
    internal static double ConsensusDrift(double delta) =>
        PiecewiseLinear(delta,
            (-0.25, 0.05),  // sharp consensus deterioration
            (-0.10, 0.20),
            (-0.03, 0.38),
            ( 0.00, 0.50),  // stable consensus
            ( 0.03, 0.62),
            ( 0.10, 0.80),
            ( 0.20, 0.95),
            ( 0.30, 1.00)); // dramatic consensus improvement

    /// <summary>
    /// Linearly interpolates between sorted (x → y) breakpoints.
    /// At or below the first breakpoint returns the first y value.
    /// At or above the last breakpoint returns the last y value.
    /// Between two breakpoints the score moves smoothly so small data shifts
    /// produce proportionally small score changes instead of binary steps.
    /// </summary>
    private static double PiecewiseLinear(double x, params (double x, double y)[] pts)
    {
        if (pts.Length == 0) return 0.0;
        if (x <= pts[0].x) return pts[0].y;
        for (var i = 0; i < pts.Length - 1; i++)
        {
            if (x < pts[i + 1].x)
            {
                var t = (x - pts[i].x) / (pts[i + 1].x - pts[i].x);
                return pts[i].y + t * (pts[i + 1].y - pts[i].y);
            }
        }
        return pts[^1].y;
    }

    /// <summary>
    /// Short Volume Trend score.  Input is <c>SVR5 - SVR20</c> (Short Volume Ratio 5-day
    /// avg minus 20-day avg).  Negative values mean shorts are covering faster than their
    /// recent trend — a bullish leading signal for a squeeze setup.
    /// Positive values mean shorts are piling in — bearish pressure.
    /// </summary>
    internal static double ShortVolumeTrend(double trend) =>
        PiecewiseLinear(trend,
            (-0.15, 1.00),  // sharp short covering — extreme squeeze setup
            (-0.08, 0.85),  // rapid reversal
            (-0.04, 0.70),  // meaningful covering
            (-0.01, 0.60),  // slightly bullish
            ( 0.00, 0.50),  // neutral
            ( 0.01, 0.42),  // mild short pressure
            ( 0.04, 0.30),  // building short pressure
            ( 0.08, 0.18),  // strong short pressure
            ( 0.15, 0.05)); // extreme short piling-in

    /// <summary>
    /// Short interest as a fraction of float (e.g. 0.10 = 10 %) → 0–1 score.
    /// Low SI = minimal bearish conviction from professional short-sellers = good for longs.
    /// Replaces the former hard-cap modifier; short pressure now contributes as a proper
    /// weighted dimension rather than mutating the AnalystConviction score post-hoc.
    /// </summary>
    internal static double ShortInterestLevel(double si) =>
        PiecewiseLinear(si,
            (0.00, 0.95),   // no short interest — minimal bearish conviction
            (0.05, 0.80),
            (0.10, 0.60),
            (0.15, 0.40),
            (0.20, 0.22),
            (0.25, 0.12),
            (0.35, 0.03));  // extreme short interest — strong bearish consensus

    /// <summary>
    /// Change in short interest between two snapshots, in float-fraction units
    /// (e.g. 0.02 = SI % rose 2 pp; −0.03 = SI % fell 3 pp).
    /// Falling short interest = shorts losing conviction = bullish for longs.
    /// TipRanks snapshot delta is primary; FINRA bi-weekly ChangePercent / 100 is fallback.
    /// </summary>
    internal static double ShortInterestTrend(double delta) =>
        PiecewiseLinear(delta,
            (-0.10, 0.95),  // heavy covering — shorts capitulating
            (-0.05, 0.80),
            (-0.02, 0.65),
            ( 0.00, 0.50),  // neutral
            ( 0.02, 0.35),
            ( 0.05, 0.20),
            ( 0.10, 0.05)); // heavy piling-in — accelerating short pressure

    /// <summary>
    /// Short Volume Ratio 5-day average (SVR5) used as an absolute short-activity level proxy
    /// when SI % of float is unavailable.  SVR5 is the fraction of daily trading volume that
    /// is short (e.g. 0.45 = 45 % short volume).  High SVR5 = more active short-side positioning.
    /// Inverted: low short volume fraction → high score (less bearish pressure).
    /// </summary>
    internal static double ShortVolumeLevelFromSvr(double svr5) =>
        PiecewiseLinear(svr5,
            (0.20, 0.90),   // very low short volume fraction — light short-side activity
            (0.30, 0.75),
            (0.40, 0.55),
            (0.50, 0.35),   // half of daily volume is short — elevated pressure
            (0.60, 0.18),
            (0.70, 0.05));  // extreme short volume fraction — heavy positioning

    /// <summary>
    /// Days-to-cover (short position ÷ average daily volume) → 0–1 score.
    /// Higher DTC = shorts are more trapped and take longer to exit.
    /// For the <c>ShortPressure</c> dimension: high DTC = more committed short pressure.
    /// Very high DTC can amplify any positive catalyst into a squeeze — reflected in
    /// <see cref="InvestmentProfile.IsSqueezeSetup"/> classification separately.
    /// </summary>
    internal static double DaysToCover(double dtc) =>
        PiecewiseLinear(dtc,
            ( 0.0, 0.90),   // very low short pressure
            ( 2.0, 0.80),
            ( 5.0, 0.60),
            ( 7.0, 0.45),
            (10.0, 0.30),
            (14.0, 0.15),
            (20.0, 0.05));  // extreme commitment — shorts require many days to unwind

    // ── Factor Ring curves ────────────────────────────────────────────────────────

    /// <summary>
    /// Zacks Rank (1–5) as an absolute-level leaf.  Non-linear: the cliff between Rank 1
    /// and Rank 2 is larger than a linear scale suggests, and Rank 4 is near-worthless.
    /// Calibration: 1=100, 2=72, 3=40, 4=10, 5=0.
    /// </summary>
    internal static double ZacksRankLevel(byte rank) => rank switch
    {
        1 => 1.00,
        2 => 0.72,
        3 => 0.40,
        4 => 0.10,
        _ => 0.00,
    };

    /// <summary>
    /// TipRanks SmartScore (1–10) combined level + change signal.
    /// Static level-base scores reflect that 9→10 is nearly equal statically but
    /// dynamically huge: a stock rising TO 10 scores significantly higher than one parked at 10.
    /// Calibration (δ=0): 10=90, 9=89, 8=77, 7=64.  Change examples: 9→10=94, 8→10=97,
    /// 5→9=91, 10→9=82.
    /// </summary>
    internal static double SmartScoreWithMomentum(int current, int? previous)
    {
        var level = current switch
        {
            10 => 0.90,
            9  => 0.89,
            8  => 0.77,
            7  => 0.64,
            6  => 0.50,
            5  => 0.35,
            4  => 0.19,
            3  => 0.02,
            _  => 0.00,
        };

        if (previous is not int prev)
            return Math.Clamp(level * 0.94, 0.0, 1.0); // slight discount for unknown trajectory

        var delta = current - prev;
        var adj = (delta, current) switch
        {
            ( >= 2, 10)  => +0.07,  // large rise to top (e.g. 8→10): strongest actionable signal
            (    1, 10)  => +0.04,  // clean step to 10 (9→10)
            ( >= 3, >= 8)=> +0.02,  // big jump to high tier (e.g. 5→9)
            ( >= 1, >= 7)=> +0.03,  // rise within upper range
            ( >= 1, _)   => +0.01,  // improvement in lower range
            (    0, _)   =>  0.00,  // unchanged: use level base directly
            (   -1, >= 8)=> -0.07,  // downgrade from upper tier (e.g. 10→9)
            (   -1, _)   => -0.05,  // downgrade in lower range
            _            => -0.13,  // large drop: heavy penalty
        };

        return Math.Clamp(level + adj, 0.0, 1.0);
    }

    /// <summary>TipRanks SmartScore (1–10) normalised to [0, 1] — pure level, no change component.
    /// Used as a floor/anchor signal in ForwardMomentumScore where change is already captured separately.</summary>
    internal static double SmartScoreLevel(int smartScore) => Math.Clamp((smartScore - 1) / 9.0, 0.0, 1.0);

    /// <summary>
    /// News sentiment score from TipRanks (0–1 where 1 = strongly positive).
    /// Applies a mild S-curve so neutral-ish values (0.45–0.55) are closer to 0.50,
    /// and strong positive/negative signals are amplified.
    /// </summary>
    internal static double NewsSentiment(double score) =>
        PiecewiseLinear(score,
            (0.00, 0.05),  // strongly negative news cycle
            (0.25, 0.20),
            (0.40, 0.38),
            (0.50, 0.50),  // neutral
            (0.60, 0.65),
            (0.75, 0.82),
            (1.00, 1.00)); // very positive news momentum

    /// <summary>
    /// Blogger/retail sentiment: fraction of blogger opinions that are positive (0–1).
    /// Retail sentiment is a weak signal — curve is compressed toward centre.
    /// </summary>
    internal static double BloggerSentiment(double ratioPositive) =>
        PiecewiseLinear(ratioPositive,
            (0.00, 0.15),  // almost universal retail bearishness
            (0.25, 0.30),
            (0.40, 0.42),
            (0.50, 0.50),  // neutral
            (0.60, 0.60),
            (0.75, 0.72),
            (1.00, 0.88)); // universal bullishness (contrarian ceiling — avoid 1.0)

    /// <summary>
    /// EPS forward estimate revision trend: % change in current-year EPS consensus
    /// between the two most recent Zacks snapshots.
    /// Positive = street raising estimates (bullish); negative = cutting (bearish).
    /// </summary>
    internal static double EpsEstimateRevision(double changePct) =>
        PiecewiseLinear(changePct,
            (-0.20, 0.00),  // heavy estimate cuts — reset cycle in progress
            (-0.10, 0.10),
            (-0.03, 0.30),
            ( 0.00, 0.45),  // flat — no revision momentum
            ( 0.03, 0.60),
            ( 0.08, 0.78),
            ( 0.15, 0.92),
            ( 0.25, 1.00)); // strong consensus upgrade cycle

    /// <summary>
    /// Gross margin OLS slope (annual, fraction per year) scoring curve.
    /// Positive = moat widening; negative = pricing power eroding.
    /// Mirrors <see cref="FcfTrend"/> semantics.
    /// </summary>
    internal static double GrossMarginTrend(double slope) =>
        PiecewiseLinear(slope,
            (-0.06, 0.05),  // sharply deteriorating gross margin
            (-0.02, 0.20),
            (-0.01, 0.35),
            ( 0.00, 0.50),  // flat gross margin
            ( 0.01, 0.65),
            ( 0.02, 0.80),
            ( 0.05, 1.00)); // strongly expanding gross margin (moat widening)

    /// <summary>
    /// Interest coverage ratio (EBIT / interest expense) scoring curve.
    /// &lt; 1.5× = distressed debt service. &gt; 10× = conservative balance sheet.
    /// Very high ratios (30+) are common for debt-free companies — capped at 1.0.
    /// </summary>
    internal static double InterestCoverage(double coverage) =>
        PiecewiseLinear(coverage,
            ( 0.0, 0.00),   // no coverage — interest exceeds operating income
            ( 1.0, 0.05),   // barely covering interest
            ( 1.5, 0.15),   // distress boundary
            ( 2.5, 0.35),
            ( 3.5, 0.55),
            ( 5.0, 0.75),
            ( 8.0, 0.90),
            (12.0, 1.00),   // very comfortable — beyond here, all equivalent
            (30.0, 1.00));

    /// <summary>
    /// RSI(14) scoring curve for the Momentum pillar.
    /// Sweet zone 40–65: sustained momentum without being overbought.
    /// Overbought above 75: linear penalty to 0.10 at 90+.
    /// Below 30: oversold recovery signal (0.30) — not a buy, but not penalised as a trend stock.
    /// </summary>
    internal static double Rsi(double rsi) =>
        PiecewiseLinear(rsi,
            (20,  0.10),  // extreme oversold — likely distressed
            (30,  0.30),  // oversold recovery signal
            (40,  0.65),  // entering sweet zone
            (50,  0.82),
            (60,  1.00),  // peak momentum zone
            (65,  0.95),  // high end of sweet zone
            (70,  0.80),
            (75,  0.60),  // approaching overbought
            (80,  0.30),  // overbought penalty
            (90,  0.10)); // extreme overbought

    /// <summary>
    /// Free cash flow margin (FCF / Revenue) scoring curve for the Quality pillar.
    /// Negative FCF = 0. Rewards companies that convert revenue to real cash.
    /// Mirrors <see cref="NetMargin"/> — FCF is considered equally important.
    /// </summary>
    internal static double FcfMargin(double pct) =>
        // Negative FCF (capex cycle, growth investment) is penalised but graded: −3 % ≠ −20 %.
        PiecewiseLinear(pct,
            (-0.20, 0.00),  // deeply cash-negative — structural concern
            (-0.05, 0.02),
            (-0.01, 0.04),
            ( 0.00, 0.05),
            ( 0.05, 0.30),
            ( 0.10, 0.55),
            ( 0.15, 0.75),
            ( 0.20, 0.90),
            ( 0.30, 1.00));

    /// <summary>
    /// Earnings quality (OCF / Net Income) scoring curve for the Compounding Quality bridge.
    /// Based on Sloan (1996) accruals anomaly: high accruals → underperformance.
    /// &lt; 0.70 = accruals risk / working capital deterioration → 0.00.
    /// Peak at 1.10–1.30 = cash-backed earnings.
    /// &gt; 2.00 = may signal depressed earnings base.
    /// </summary>
    internal static double EarningsQuality(double ratio)
    {
        // Negative ratio = negative NI with positive OCF — cash outperforms book earnings (mining/depreciation).
        // Treat as ambiguous positive: OCF is real cash even if net income is negative.
        if (ratio < 0) return 0.35;
        return PiecewiseLinear(ratio,
            (0.00, 0.05),  // zero OCF coverage — high accruals risk
            (0.40, 0.08),
            (0.60, 0.12),
            (0.70, 0.15),  // old hard floor — now a soft inflection
            (0.90, 0.40),
            (1.00, 0.60),
            (1.10, 0.85),
            (1.20, 1.00),
            (1.50, 0.95),
            (2.00, 0.80),
            (3.00, 0.60));
    }

    /// <summary>
    /// Debt trend (YoY change in net debt) scoring curve for the Quality pillar.
    /// Inverted: decreasing debt = better balance sheet = higher score.
    /// +30% debt accumulation = 0.0; −10% debt reduction = 0.90.
    /// </summary>
    internal static double DebtTrend(double pctChange) =>
        PiecewiseLinear(pctChange,
            (-0.20, 1.00),  // significant debt reduction
            (-0.10, 0.90),
            (-0.05, 0.80),
            ( 0.00, 0.65),  // flat
            ( 0.05, 0.50),
            ( 0.10, 0.35),
            ( 0.20, 0.18),
            ( 0.30, 0.00)); // heavy debt accumulation

    /// <summary>
    /// Current ratio (current assets / current liabilities) scoring curve for the Quality pillar.
    /// Liquidity sweet spot 1.5–2.5: healthy buffer without excessive idle cash.
    /// &lt; 0.80 = distressed liquidity. &gt; 4.0 = capital inefficiency.
    /// </summary>
    internal static double CurrentRatio(double ratio) =>
        PiecewiseLinear(ratio,
            (0.00, 0.00),
            (0.80, 0.10),
            (1.00, 0.50),
            (1.50, 0.90),
            (2.00, 1.00),
            (2.50, 1.00),
            (3.00, 0.85),
            (4.00, 0.70),
            (6.00, 0.55));  // excessive cash = capital inefficiency

    /// <summary>
    /// Institutional ownership scoring curve for the Conviction pillar.
    /// Input is a decimal fraction (e.g. 0.55 = 55 %).
    /// O'Neil sweet spot 40–70 %: strong sponsorship without forced-selling risk.
    /// &lt; 10 % = undiscovered or avoided. &gt; 85 % = forced selling risk when funds rebalance.
    /// </summary>
    internal static double InstitutionalOwnership(double pct) =>
        PiecewiseLinear(pct,
            (0.00, 0.20),
            (0.10, 0.30),
            (0.25, 0.65),
            (0.40, 0.90),
            (0.55, 1.00),
            (0.70, 1.00),
            (0.80, 0.80),
            (0.85, 0.60),  // forced-selling risk from institutional crowding
            (1.00, 0.40));

    /// <summary>
    /// 5-year revenue CAGR scoring curve for the Growth pillar.
    /// Uses the same piecewise-linear family as <see cref="RevenueGrowth"/> — the EDGAR
    /// 5-year filed CAGR is the authoritative long-term version of the same signal.
    /// </summary>
    internal static double RevenueCagr(double cagr) => RevenueGrowth(cagr);

    /// <summary>
    /// Relative volume scoring curve for the Momentum pillar.
    /// &lt; 0.5 = light activity. 1.0 = average. ≥ 2.5 = breakout-level volume (CAN SLIM confirmation).
    /// </summary>
    internal static double RelativeVolume(double relVol) =>
        PiecewiseLinear(relVol,
            (0.00, 0.10),
            (0.50, 0.20),
            (1.00, 0.50),
            (1.50, 0.70),
            (2.00, 0.85),
            (2.50, 1.00),
            (4.00, 1.00));

    /// <summary>
    /// Piotroski F-Score (0–9) scoring curve for the Value Catalyst bridge.
    /// Linear: score / 9 → [0, 1]. Score ≥ 7 = strong balance sheet improvement.
    /// Based on Piotroski (2000): the 9-point F-score predicts value stock returns.
    /// </summary>
    internal static double Piotroski(int score) =>
        Math.Clamp(score / 9.0, 0.0, 1.0);

    /// <summary>
    /// 52-week high proximity scoring curve for the Value Catalyst bridge.
    /// Input is <c>FiftyTwoWeekHighDistance</c> — a fraction ≤ 0 (e.g. -0.078 = 7.8 % below high).
    /// Near or above the 52-week high = O'Neil CAN SLIM breakout territory.
    /// </summary>
    internal static double FiftyTwoWeekHighProximity(double distance) =>
        PiecewiseLinear(distance,
            (-0.50, 0.05),  // far below 52W high
            (-0.30, 0.20),
            (-0.15, 0.45),
            (-0.10, 0.60),
            (-0.05, 0.80),
            (-0.02, 0.92),
            ( 0.00, 1.00),  // at 52W high = breakout
            ( 0.05, 1.00)); // above 52W high — confirmed breakout

    /// <summary>
    /// FCF margin trend (OLS slope of FCF margin over 8 quarters) for the Compounding Quality bridge.
    /// Centred at 0.50 (flat FCF margin). Positive slope = improving cash generation.
    /// </summary>
    internal static double FcfTrend(double slope) =>
        PiecewiseLinear(slope,
            (-0.05, 0.05),  // sharply deteriorating FCF margin
            (-0.02, 0.20),
            (-0.01, 0.35),
            ( 0.00, 0.50),  // flat FCF margin
            ( 0.01, 0.65),
            ( 0.02, 0.80),
            ( 0.05, 1.00)); // strongly improving FCF margin

    /// <summary>
    /// R&amp;D intensity (R&amp;D / Revenue) scoring curve for the Compounding Quality bridge.
    /// Positive for tech/pharma moat building. Peak at 15–20 % — sustained innovation investment.
    /// 0 % = no R&amp;D (neutral-ish at 0.20 — not penalised for non-R&amp;D industries).
    /// &gt; 40 % may signal excessive burn without commercialisation.
    /// </summary>
    internal static double RdIntensity(double rdToRevenue) =>
        rdToRevenue < 0 ? 0.20 : PiecewiseLinear(rdToRevenue,
            (0.00, 0.20),  // no R&D — industry-agnostic neutral
            (0.03, 0.45),
            (0.07, 0.70),
            (0.10, 0.85),
            (0.15, 0.95),
            (0.20, 1.00),
            (0.30, 0.90),
            (0.50, 0.65)); // excessive R&D burn

    /// <summary>
    /// Score velocity (OLS slope of OverallScore over 20 trading days) scoring curve.
    /// Input is score points per calendar day (e.g. +0.2 = +0.2 pts/day).
    /// Neutral at 0 (0.50), strongly rising at ≥ +0.3/day, strongly falling at ≤ −0.3/day.
    /// Based on Jegadeesh &amp; Titman (1993) momentum persistence: trend continuation over 2–12 weeks.
    /// </summary>
    internal static double ScoreVelocity20D(double slopePerDay) =>
        PiecewiseLinear(slopePerDay,
            (-0.50, 0.00),
            (-0.30, 0.10),
            (-0.10, 0.30),
            ( 0.00, 0.50),
            ( 0.10, 0.70),
            ( 0.30, 0.90),
            ( 0.50, 1.00));

    /// <summary>
    /// SBC-adjusted FCF margin: (OCF − CapEx − SBC) / Revenue.
    /// Stricter than raw FCF margin — penalises dilution-funded growth.
    /// Peak at ≥ 25%; negative = value-destroying.
    /// </summary>
    internal static double SbcAdjustedFcfMargin(double margin) =>
        PiecewiseLinear(margin,
            (-0.10, 0.00),
            ( 0.00, 0.20),
            ( 0.05, 0.40),
            ( 0.10, 0.55),
            ( 0.15, 0.70),
            ( 0.20, 0.85),
            ( 0.25, 0.95),
            ( 0.35, 1.00));

    /// <summary>
    /// YoY dilution rate: positive = dilution, negative = buybacks.
    /// −5% buyback = 1.0; neutral = 0.50; &gt; 5% dilution = 0.0.
    /// </summary>
    internal static double DilutionRate(double rate) =>
        PiecewiseLinear(rate,
            (-0.05, 1.00),
            (-0.02, 0.80),
            ( 0.00, 0.55),
            ( 0.02, 0.30),
            ( 0.05, 0.10),
            ( 0.10, 0.00));

    /// <summary>
    /// OLS slope of SGA/Revenue over 5 years.
    /// Negative slope = operating leverage improving (scale economies).
    /// Positive slope = SGA outpacing revenue (loss of efficiency).
    /// </summary>
    internal static double SgaLeverage(double slope) =>
        PiecewiseLinear(slope,
            (-0.03, 1.00),
            (-0.01, 0.80),
            ( 0.00, 0.50),
            ( 0.01, 0.30),
            ( 0.03, 0.10),
            ( 0.05, 0.00));

    /// <summary>
    /// OLS slope of quarterly net margin. Positive = margin expanding.
    /// Similar thresholds to GrossMarginTrend but slightly tighter (net margin moves less).
    /// </summary>
    internal static double NetMarginTrend(double slope) =>
        PiecewiseLinear(slope,
            (-0.02, 0.00),
            (-0.005, 0.25),
            ( 0.00, 0.50),
            ( 0.005, 0.70),
            ( 0.01, 0.85),
            ( 0.02, 1.00));

    /// <summary>
    /// OLS slope of YoY quarterly revenue growth rates.
    /// Positive slope = growth accelerating. Strong inflection = 1.0.
    /// </summary>
    internal static double RevenueAcceleration(double slope) =>
        PiecewiseLinear(slope,
            (-0.10, 0.00),
            (-0.03, 0.20),
            ( 0.00, 0.45),
            ( 0.02, 0.65),
            ( 0.05, 0.80),
            ( 0.10, 0.95),
            ( 0.15, 1.00));

    /// <summary>
    /// OLS slope of quarterly ROE. Positive = capital efficiency improving.
    /// </summary>
    internal static double RoeTrend(double slope) =>
        PiecewiseLinear(slope,
            (-0.03, 0.00),
            (-0.01, 0.25),
            ( 0.00, 0.50),
            ( 0.005, 0.65),
            ( 0.01, 0.80),
            ( 0.02, 0.95),
            ( 0.03, 1.00));

    // ── EPS Curve Shape curves (E-22) ─────────────────────────────────────────

    /// <summary>
    /// OLS slope of quarterly diluted EPS over 8 quarters.
    /// Units: $/quarter. A slope of 0.10 means EPS grows by ~$0.10/quarter.
    /// Normalised by dividing by latest EPS to get a growth-rate-like value
    /// before calling this curve.
    /// Centred at 0 (flat); peak at ≥ 10% per quarter relative growth.
    /// </summary>
    internal static double EpsCurveTrajectory(double normalisedSlope) =>
        PiecewiseLinear(normalisedSlope,
            (-0.15, 0.00),  // EPS declining fast
            (-0.05, 0.15),
            (-0.02, 0.30),
            ( 0.00, 0.42),  // flat EPS
            ( 0.02, 0.58),
            ( 0.05, 0.75),
            ( 0.08, 0.88),
            ( 0.12, 0.96),
            ( 0.20, 1.00)); // very strong EPS ramp

    /// <summary>
    /// R² of the EPS OLS fit: how smooth/consistent the upward curve is.
    /// R² ≥ 0.85 = textbook compounder (MSFT, AAPL). R² ≤ 0.30 = erratic earnings.
    /// This is a quality multiplier — high R² amplifies the trajectory signal.
    /// </summary>
    internal static double EpsCurveSmoothness(double r2) =>
        PiecewiseLinear(r2,
            (0.00, 0.10),  // no fit at all — random walk
            (0.20, 0.25),
            (0.40, 0.42),
            (0.50, 0.50),  // mediocre fit
            (0.65, 0.65),
            (0.80, 0.82),
            (0.90, 0.93),
            (1.00, 1.00)); // perfect linear growth

    /// <summary>
    /// YoY EPS growth for the most recent quarter.
    /// Similar to existing EPS CAGR curves but quarterly resolution.
    /// Negative growth is strongly penalised; > 30% is very bullish.
    /// </summary>
    internal static double EpsYoYGrowth(double growthFraction) =>
        PiecewiseLinear(growthFraction,
            (-0.50, 0.00),  // EPS halved YoY
            (-0.20, 0.10),
            (-0.05, 0.28),
            ( 0.00, 0.38),  // flat EPS
            ( 0.05, 0.50),
            ( 0.10, 0.60),
            ( 0.20, 0.78),
            ( 0.30, 0.88),
            ( 0.50, 0.96),
            ( 1.00, 1.00)); // EPS doubled YoY

    /// <summary>
    /// Revenue-EPS divergence: (EPS growth rate − Revenue growth rate).
    /// Positive = EPS growing faster than revenue = margin expansion (operating leverage).
    /// Negative = revenue growing faster = margin compression (losing pricing power or over-investing).
    /// Centred at 0 (no divergence). Mild positive divergence is healthy; extreme is suspicious.
    /// </summary>
    internal static double RevenueEpsDivergence(double divergence) =>
        PiecewiseLinear(divergence,
            (-0.30, 0.05),  // severe margin compression
            (-0.15, 0.18),
            (-0.05, 0.35),
            ( 0.00, 0.48),  // EPS and revenue growing in lockstep
            ( 0.05, 0.62),  // mild margin expansion
            ( 0.10, 0.75),
            ( 0.20, 0.88),  // strong operating leverage
            ( 0.30, 0.95),
            ( 0.50, 1.00)); // extreme — possible one-time item, still scored high
}
