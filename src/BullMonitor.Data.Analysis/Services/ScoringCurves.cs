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
        ["EpsBeatStreak"]          = "EPS Beat Streak",
        ["RevenueBeatStreak"]      = "Revenue Beat Streak",
        ["PtRevisionVelocity"]     = "PT Revision Velocity",
        ["HedgeFundAccumulation"]  = "Hedge Fund Accumulation",
        ["OptionsSentiment"]       = "Options Sentiment",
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

    internal static double PeRatio(double pe) => pe switch
    {
        < 0  => 0.0,   // Negative earnings
        < 5  => 0.30,  // Suspiciously cheap — possible value trap
        < 15 => 1.0,   // Classic deep-value territory
        < 25 => 0.75,  // Fair valuation
        < 35 => 0.45,  // Paying a growth premium
        < 50 => 0.30,  // High but justifiable for quality growth stocks
        < 75 => 0.15,  // Very elevated — requires exceptional growth
        _    => 0.05,  // Speculative territory
    };

    internal static double PegRatio(double peg) => peg switch
    {
        < 0   => 0.0,   // Negative earnings or negative growth
        < 0.5 => 0.90,  // Potentially undervalued for growth
        < 1.0 => 1.0,   // Peter Lynch sweet spot: growth at a fair price
        < 2.0 => 0.60,
        < 3.0 => 0.30,
        _     => 0.05,
    };

    internal static double PriceToBook(double pb) => pb switch
    {
        < 0   => 0.0,
        < 1.0 => 0.90,  // Trading below book value
        < 3.0 => 0.70,  // Normal for most industries
        < 5.0 => 0.40,
        _     => 0.10,
    };

    internal static double PriceToSales(double ps) => ps switch
    {
        < 0    => 0.0,
        < 1.0  => 0.90,  // Below 1× sales — uncommon, often deep value
        < 2.0  => 1.0,   // Sweet spot for most traditional industries
        < 5.0  => 0.70,  // Acceptable growth premium
        < 10.0 => 0.40,  // Elevated — typical for tech / SaaS
        < 20.0 => 0.20,  // Very high — requires strong revenue growth
        < 40.0 => 0.10,  // Exceptional growth story required (e.g. AI-cycle leaders)
        _      => 0.05,
    };

    internal static double ReturnOnEquity(double roe) => roe switch
    {
        < 0   => 0.0,
        < 10  => 0.30,
        < 20  => 0.65,
        < 30  => 0.85,
        < 50  => 1.0,   // Exceptional profitability (e.g. asset-light tech, strong moats)
        < 100 => 0.90,  // Very high — still excellent but may reflect some leverage
        _     => 0.70,  // Extreme ROE (>100 %) likely driven by negative/tiny equity base
    };

    internal static double EpsGrowth(double growth) => growth switch
    {
        < -0.20 => 0.0,
        < -0.05 => 0.10,  // Meaningful decline
        < 0.0   => 0.25,  // Slight decline
        < 0.10  => 0.45,  // Flat to low growth
        < 0.20  => 0.65,
        < 0.30  => 0.80,
        < 0.50  => 0.92,
        _       => 1.0,
    };

    internal static double RevenueGrowth(double growth) => growth switch
    {
        < -0.10 => 0.0,
        < -0.05 => 0.05,
        < 0.0   => 0.15,  // Slight contraction — concerning
        < 0.05  => 0.35,  // Flat — not growing
        < 0.10  => 0.55,
        < 0.20  => 0.75,
        < 0.30  => 0.90,
        _       => 1.0,
    };

    internal static double AnalystUpside(double upside) => upside switch
    {
        < -0.20 => 0.0,
        < -0.10 => 0.05,
        < 0.0   => 0.15,  // Below current price — mild warning
        < 0.05  => 0.30,  // Near-flat upside — unconvincing
        < 0.10  => 0.50,
        < 0.20  => 0.70,
        < 0.30  => 0.85,
        _       => 1.0,
    };

    internal static double EpsSurprise(double surprise) => surprise switch
    {
        < -1.0  => 0.0,
        < -0.25 => 0.10,  // Significant miss
        < 0.0   => 0.25,  // Mild miss
        < 0.05  => 0.40,  // In-line (barely beat)
        < 0.15  => 0.60,  // Solid beat
        < 0.50  => 0.80,
        _       => 1.0,   // Blow-out beat
    };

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
    /// Approximate mapping back to percentage change:
    ///   0.75 ≈ avg raise of +18 % | 0.65 ≈ +9 % | 0.50 = 0 % | 0.35 ≈ −9 % | 0.25 ≈ −18 %.
    /// </summary>
    internal static double PtRevisionVelocity(double weightedComposite) => weightedComposite switch
    {
        >= 0.75 => 1.0,   // strong consensus raises (avg ≥ +18 %)
        >= 0.65 => 0.85,  // solid raises (~+9–17 %)
        >= 0.55 => 0.70,  // mild net positive
        >= 0.45 => 0.55,  // approximately neutral
        >= 0.35 => 0.35,  // mild net negative
        >= 0.25 => 0.20,  // avg cuts (~−9–18 %)
        _       => 0.05,  // strong consensus cuts (avg ≥ −18 %)
    };

    /// <summary>
    /// Hedge-fund share accumulation score.  Input is the latest quarter's
    /// <c>SharesChange / TotalShares</c> (e.g. 0.05 = +5 %).
    /// </summary>
    internal static double HedgeFundAccumulation(double changeFraction) => changeFraction switch
    {
        >= 0.05    => 1.0,   // Added > 5% of total — strong conviction buying
        >= 0.02    => 0.85,
        >= 0.005   => 0.70,
        >= 0.0005  => 0.55,  // Slight accumulation
        >= -0.0005 => 0.50,  // Effectively flat
        >= -0.005  => 0.35,
        >= -0.02   => 0.20,
        _          => 0.05,  // Strong distribution
    };

    /// <summary>
    /// Put/call ratio scoring curve.  Lower ratio = more calls than puts = bullish.
    /// Input is the average PCR over recent trading days.
    /// </summary>
    internal static double PutCallRatio(double pcr) => pcr switch
    {
        <= 0.6 => 1.0,   // Strongly bullish options positioning
        <= 0.8 => 0.85,
        <= 1.0 => 0.65,  // Slightly bullish to neutral
        <= 1.2 => 0.45,
        <= 1.5 => 0.25,
        _      => 0.05,  // Heavily bearish options skew
    };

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
        return m switch
        {
            >= 0.60 => 1.00,  // Exceptional 12M return
            >= 0.40 => 0.90,
            >= 0.25 => 0.78,
            >= 0.15 => 0.64,
            >= 0.05 => 0.48,  // Barely positive — market-lagging
            >= 0.00 => 0.32,  // Flat
            >= -0.10 => 0.18,
            >= -0.25 => 0.08,
            _ => 0.02,
        };
    }

    internal static double DividendYield(double yield) => yield switch
    {
        <= 0   => 0.0,
        < 0.01 => 0.10,
        < 0.02 => 0.50,
        < 0.04 => 0.90,  // Good income
        < 0.06 => 1.0,   // Ideal income territory
        < 0.08 => 0.70,  // Stretched — monitor payout ratio
        _      => 0.35,  // Very likely a yield trap
    };
}
