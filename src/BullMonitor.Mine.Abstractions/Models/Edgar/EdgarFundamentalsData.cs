namespace BullMonitor.Mine.Abstractions.Edgar;

/// <summary>
/// Complete EDGAR XBRL fundamental data for a single company,
/// sourced from the <c>companyfacts</c> endpoint.
/// Every named series may be null when the company has never reported that concept
/// (e.g. a non-dividend-paying stock will have null <see cref="DividendsPaid"/>).
/// </summary>
public sealed class EdgarFundamentalsData
{
    public required string Symbol { get; init; }

    /// <summary>SEC Central Index Key, zero-padded to 10 digits.</summary>
    public required string Cik { get; init; }

    /// <summary>Legal company name as registered with the SEC.</summary>
    public required string EntityName { get; init; }

    // ── Income statement ──────────────────────────────────────────────────────

    /// <summary>Total revenues / net sales (us-gaap:Revenues or ASC-606 variant).</summary>
    public EdgarConceptSeries? Revenue { get; init; }

    /// <summary>Gross profit after cost of revenue.</summary>
    public EdgarConceptSeries? GrossProfit { get; init; }

    /// <summary>Cost of revenue / cost of goods sold.</summary>
    public EdgarConceptSeries? CostOfRevenue { get; init; }

    /// <summary>Operating income (loss).</summary>
    public EdgarConceptSeries? OperatingIncome { get; init; }

    /// <summary>Net income (loss) attributable to the parent.</summary>
    public EdgarConceptSeries? NetIncome { get; init; }

    /// <summary>Research and development expense.</summary>
    public EdgarConceptSeries? ResearchAndDevelopment { get; init; }

    /// <summary>Selling, general and administrative expense.</summary>
    public EdgarConceptSeries? SellingGeneralAdministrative { get; init; }

    /// <summary>Income tax expense (benefit).</summary>
    public EdgarConceptSeries? IncomeTax { get; init; }

    /// <summary>Investment / interest income.</summary>
    public EdgarConceptSeries? InterestIncome { get; init; }

    // ── EPS ───────────────────────────────────────────────────────────────────

    /// <summary>Basic EPS (USD/share).</summary>
    public EdgarConceptSeries? EpsBasic { get; init; }

    /// <summary>Diluted EPS (USD/share).</summary>
    public EdgarConceptSeries? EpsDiluted { get; init; }

    // ── Cash flow statement ───────────────────────────────────────────────────

    /// <summary>Net cash from operating activities.</summary>
    public EdgarConceptSeries? OperatingCashFlow { get; init; }

    /// <summary>Net cash from investing activities.</summary>
    public EdgarConceptSeries? InvestingCashFlow { get; init; }

    /// <summary>Net cash from financing activities.</summary>
    public EdgarConceptSeries? FinancingCashFlow { get; init; }

    /// <summary>Capital expenditures (payments to acquire PP&amp;E).</summary>
    public EdgarConceptSeries? CapitalExpenditures { get; init; }

    // ── Balance sheet ─────────────────────────────────────────────────────────

    /// <summary>Cash and cash equivalents.</summary>
    public EdgarConceptSeries? Cash { get; init; }

    /// <summary>Total assets.</summary>
    public EdgarConceptSeries? TotalAssets { get; init; }

    /// <summary>Total liabilities.</summary>
    public EdgarConceptSeries? TotalLiabilities { get; init; }

    /// <summary>Stockholders' equity.</summary>
    public EdgarConceptSeries? StockholdersEquity { get; init; }

    /// <summary>Long-term debt.</summary>
    public EdgarConceptSeries? LongTermDebt { get; init; }

    /// <summary>Retained earnings (accumulated deficit).</summary>
    public EdgarConceptSeries? RetainedEarnings { get; init; }

    // ── Share data ────────────────────────────────────────────────────────────

    /// <summary>
    /// Weighted-average diluted shares outstanding (from the income statement).
    /// Use this for per-share calculations; more reliable than the DEI instant value.
    /// </summary>
    public EdgarConceptSeries? SharesOutstandingDiluted { get; init; }

    /// <summary>Common shares outstanding at period end (DEI instant value).</summary>
    public EdgarConceptSeries? SharesOutstandingInstant { get; init; }

    // ── Shareholder returns ───────────────────────────────────────────────────

    /// <summary>Cash dividends paid to common stockholders.</summary>
    public EdgarConceptSeries? DividendsPaid { get; init; }

    /// <summary>Stock-based compensation expense.</summary>
    public EdgarConceptSeries? StockBasedCompensation { get; init; }
}
