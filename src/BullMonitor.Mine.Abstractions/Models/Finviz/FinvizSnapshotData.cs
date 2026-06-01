namespace BullMonitor.Mine.Abstractions.Finviz;

/// <summary>
/// Live snapshot of ~72 Finviz metrics for a single stock, scraped from
/// <c>finviz.com/quote.ashx?t={TICKER}</c>.
/// Percentage fields are stored as decimal fractions (e.g. 0.0421 = 4.21%)
/// to be consistent with the rest of the scoring engine.
/// Null means the field was absent or shown as "-" in Finviz.
/// </summary>
public sealed class FinvizSnapshotData
{
    public required string Symbol { get; init; }

    // ── Index / identity ──────────────────────────────────────────────────────

    /// <summary>Index membership string, e.g. "DJIA, NDX, S&amp;P 500".</summary>
    public string? IndexMembership { get; init; }

    /// <summary>IPO date.</summary>
    public DateOnly? IpoDate { get; init; }

    /// <summary>Number of full-time employees.</summary>
    public int? Employees { get; init; }

    // ── Valuation ─────────────────────────────────────────────────────────────

    /// <summary>Trailing twelve-month P/E ratio.</summary>
    public decimal? PeRatio { get; init; }

    /// <summary>Forward (NTM) P/E ratio.</summary>
    public decimal? ForwardPeRatio { get; init; }

    /// <summary>PEG ratio (P/E divided by EPS growth rate).</summary>
    public decimal? PegRatio { get; init; }

    /// <summary>Price-to-Sales (ttm).</summary>
    public decimal? PriceToSales { get; init; }

    /// <summary>Price-to-Book.</summary>
    public decimal? PriceToBook { get; init; }

    /// <summary>Price-to-Cash-Flow (ttm).</summary>
    public decimal? PriceToCashFlow { get; init; }

    /// <summary>Price-to-Free-Cash-Flow (ttm).</summary>
    public decimal? PriceToFreeCashFlow { get; init; }

    /// <summary>Enterprise Value / EBITDA.</summary>
    public decimal? EvToEbitda { get; init; }

    /// <summary>Enterprise Value / Sales.</summary>
    public decimal? EvToSales { get; init; }

    /// <summary>Market capitalisation (USD).</summary>
    public decimal? MarketCap { get; init; }

    /// <summary>Enterprise Value (USD).</summary>
    public decimal? EnterpriseValue { get; init; }

    // ── Per-share data ────────────────────────────────────────────────────────

    /// <summary>Book value per share.</summary>
    public decimal? BookPerShare { get; init; }

    /// <summary>Cash per share.</summary>
    public decimal? CashPerShare { get; init; }

    /// <summary>Trailing twelve-month EPS.</summary>
    public decimal? EpsTtm { get; init; }

    /// <summary>Analyst consensus EPS estimate for next fiscal year.</summary>
    public decimal? EpsNextYearEstimate { get; init; }

    /// <summary>Analyst consensus EPS estimate for next quarter.</summary>
    public decimal? EpsNextQuarterEstimate { get; init; }

    // ── EPS growth rates (decimal fractions) ──────────────────────────────────

    /// <summary>Expected EPS growth this fiscal year.</summary>
    public double? EpsThisYearGrowth { get; init; }

    /// <summary>Expected EPS growth rate for next fiscal year.</summary>
    public double? EpsNextYearGrowth { get; init; }

    /// <summary>Analyst consensus EPS growth rate over next 5 years.</summary>
    public double? EpsNext5YearGrowth { get; init; }

    /// <summary>EPS CAGR over past 3 years / past 5 years.</summary>
    public double? EpsPast3YearGrowth { get; init; }
    public double? EpsPast5YearGrowth { get; init; }

    /// <summary>EPS year-over-year growth (trailing twelve months).</summary>
    public double? EpsYoyTtmGrowth { get; init; }

    /// <summary>EPS quarter-over-quarter growth.</summary>
    public double? EpsQoqGrowth { get; init; }

    /// <summary>Most-recent earnings surprise (EPS actual vs estimate, as fraction).</summary>
    public double? EpsSurprisePercent { get; init; }

    // ── Revenue / income ──────────────────────────────────────────────────────

    /// <summary>Annual revenue (USD).</summary>
    public decimal? Revenue { get; init; }

    /// <summary>Annual net income (USD).</summary>
    public decimal? Income { get; init; }

    // ── Revenue growth rates ──────────────────────────────────────────────────

    public double? SalesPast3YearGrowth { get; init; }
    public double? SalesPast5YearGrowth { get; init; }
    public double? SalesYoyTtmGrowth { get; init; }
    public double? SalesQoqGrowth { get; init; }

    /// <summary>Most-recent revenue surprise (actual vs estimate, as fraction).</summary>
    public double? SalesSurprisePercent { get; init; }

    // ── Profitability margins (decimal fractions) ─────────────────────────────

    public double? GrossMargin { get; init; }
    public double? OperatingMargin { get; init; }
    public double? ProfitMargin { get; init; }

    // ── Returns (decimal fractions) ───────────────────────────────────────────

    public double? ReturnOnAssets { get; init; }
    public double? ReturnOnEquity { get; init; }
    public double? ReturnOnInvestedCapital { get; init; }

    // ── Balance sheet ─────────────────────────────────────────────────────────

    public decimal? QuickRatio { get; init; }
    public decimal? CurrentRatio { get; init; }
    public decimal? DebtToEquity { get; init; }
    public decimal? LtDebtToEquity { get; init; }

    // ── Dividends ─────────────────────────────────────────────────────────────

    /// <summary>Annual dividend estimate (USD).</summary>
    public decimal? DividendEstimate { get; init; }

    /// <summary>Annual dividend yield estimate (decimal fraction).</summary>
    public double? DividendYieldEstimate { get; init; }

    /// <summary>Trailing twelve-month dividend (USD).</summary>
    public decimal? DividendTtm { get; init; }

    /// <summary>Trailing twelve-month dividend yield (decimal fraction).</summary>
    public double? DividendYieldTtm { get; init; }

    /// <summary>Ex-dividend date.</summary>
    public DateOnly? DividendExDate { get; init; }

    /// <summary>Dividend CAGR over past 3 years.</summary>
    public double? DividendGrowth3Year { get; init; }

    /// <summary>Dividend CAGR over past 5 years.</summary>
    public double? DividendGrowth5Year { get; init; }

    /// <summary>Dividend payout ratio (decimal fraction).</summary>
    public double? PayoutRatio { get; init; }

    // ── Analyst / ownership ───────────────────────────────────────────────────

    /// <summary>Analyst recommendation: 1.0=Strong Buy … 5.0=Strong Sell.</summary>
    public double? AnalystRecommendation { get; init; }

    /// <summary>Mean analyst price target (USD).</summary>
    public decimal? AnalystTargetPrice { get; init; }

    /// <summary>Insider ownership (decimal fraction).</summary>
    public double? InsiderOwnership { get; init; }

    /// <summary>Insider transaction activity (positive=net buying, negative=net selling).</summary>
    public double? InsiderTransaction { get; init; }

    /// <summary>Institutional ownership (decimal fraction).</summary>
    public double? InstitutionalOwnership { get; init; }

    /// <summary>Institutional transaction activity (decimal fraction).</summary>
    public double? InstitutionalTransaction { get; init; }

    // ── Short interest ────────────────────────────────────────────────────────

    /// <summary>Short interest as a fraction of float (decimal fraction).</summary>
    public double? ShortFloat { get; init; }

    /// <summary>Short interest days-to-cover ratio.</summary>
    public double? ShortRatio { get; init; }

    /// <summary>Total shares sold short.</summary>
    public long? ShortInterest { get; init; }

    // ── Shares ────────────────────────────────────────────────────────────────

    public long? SharesOutstanding { get; init; }
    public long? SharesFloat { get; init; }

    // ── Price / technical ─────────────────────────────────────────────────────

    public decimal? Price { get; init; }
    public decimal? PreviousClose { get; init; }
    public double? ChangePercent { get; init; }
    public long? Volume { get; init; }
    public long? AverageVolume { get; init; }
    public double? RelativeVolume { get; init; }

    public decimal? FiftyTwoWeekHigh { get; init; }
    public decimal? FiftyTwoWeekLow { get; init; }

    /// <summary>Percentage below 52-week high (negative fraction, e.g. -0.078 = −7.8%).</summary>
    public double? FiftyTwoWeekHighDistance { get; init; }

    /// <summary>Percentage above 52-week low (positive fraction, e.g. 0.804 = 80.4%).</summary>
    public double? FiftyTwoWeekLowDistance { get; init; }

    // ── Moving averages (% distance from current price, decimal fractions) ────

    public double? Sma20Distance { get; init; }
    public double? Sma50Distance { get; init; }
    public double? Sma200Distance { get; init; }

    // ── Volatility / momentum indicators ─────────────────────────────────────

    public double? Beta { get; init; }

    /// <summary>Average True Range (14-day), USD.</summary>
    public decimal? Atr14 { get; init; }

    /// <summary>Relative Strength Index (14-day), 0–100.</summary>
    public double? Rsi14 { get; init; }

    // ── Performance (decimal fractions) ──────────────────────────────────────

    public double? PerfWeek { get; init; }
    public double? PerfMonth { get; init; }
    public double? PerfQuarter { get; init; }
    public double? PerfHalfYear { get; init; }
    public double? PerfYtd { get; init; }
    public double? PerfYear { get; init; }
    public double? Perf3Year { get; init; }
    public double? Perf5Year { get; init; }
    public double? Perf10Year { get; init; }

    // ── Earnings event ────────────────────────────────────────────────────────

    /// <summary>
    /// Next earnings date with timing note, e.g. "May 20 AMC" (AMC=after market close,
    /// BMO=before market open). Parse separately if needed.
    /// </summary>
    public string? EarningsDate { get; init; }

    /// <summary>Parsed next earnings date derived from <see cref="EarningsDate"/>.</summary>
    public DateOnly? NextEarningsDate { get; init; }

    /// <summary>
    /// Earnings timing indicator parsed from <see cref="EarningsDate"/>.
    /// Typical values: "AMC" (after market close) or "BMO" (before market open).
    /// </summary>
    public string? EarningsDateTiming { get; init; }
}
