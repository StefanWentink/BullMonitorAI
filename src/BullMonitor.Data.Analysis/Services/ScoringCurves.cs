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
        ["SmaPosition"]           = "SMA Alignment",
        ["FiftyTwoWeekRange"]     = "52W Range",
        ["TechnicalScore"]        = "Technical Score",
        ["InvestorChange7d"]      = "Investor 7d",
        ["InvestorChange30d"]     = "Investor 30d",
        ["InvestorAcceleration"]  = "Acceleration",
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
        ["NetBuyerRatio"]         = "Net Buyer Ratio",
        ["ClusterSignal"]         = "Cluster Signal",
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
        < 50 => 0.20,
        _    => 0.05,  // Very expensive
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
        < 20.0 => 0.15,  // Very high — requires strong revenue growth
        _      => 0.05,
    };

    internal static double ReturnOnEquity(double roe) => roe switch
    {
        < 0  => 0.0,
        < 10 => 0.30,
        < 20 => 0.70,
        < 30 => 1.0,
        _    => 0.85,  // Very high ROE may reflect leverage or one-off items
    };

    internal static double EpsGrowth(double growth) => growth switch
    {
        < -0.20 => 0.0,
        < 0.0   => 0.20,
        < 0.10  => 0.50,
        < 0.20  => 0.75,
        < 0.30  => 0.90,
        _       => 1.0,
    };

    internal static double RevenueGrowth(double growth) => growth switch
    {
        < -0.10 => 0.0,
        < 0.0   => 0.10,
        < 0.05  => 0.40,
        < 0.10  => 0.65,
        < 0.20  => 0.85,
        _       => 1.0,
    };

    internal static double AnalystUpside(double upside) => upside switch
    {
        < -0.20 => 0.0,
        < 0.0   => 0.10,
        < 0.10  => 0.50,
        < 0.20  => 0.75,
        _       => 1.0,
    };

    internal static double EpsSurprise(double surprise) => surprise switch
    {
        < -1.0  => 0.0,
        < 0.0   => 0.30,
        < 0.25  => 0.60,
        < 0.50  => 0.80,
        _       => 1.0,
    };

    /// <summary>
    /// Dividend yield scoring curve. Sweet spot is 4–6 %; very high yields are penalised
    /// because they often signal a stressed payout that will eventually be cut.
    /// </summary>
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
