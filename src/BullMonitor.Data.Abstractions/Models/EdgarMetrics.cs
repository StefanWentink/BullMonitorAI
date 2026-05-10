namespace BullMonitor.Data.Abstractions.Models;

/// <summary>
/// Pre-computed fundamental metrics derived from raw <see cref="Entities.EdgarFundamental"/> rows.
/// Computed by <c>EdgarMetricsService</c> in <c>BullMonitor.Data.EF</c> and cached on
/// <see cref="StockAnalysisData"/> — no raw EF entities reach the analysis layer.
///
/// All margin/ratio fields are decimal fractions (e.g. 0.35 = 35%).
/// Null means insufficient EDGAR data to compute the metric reliably.
/// </summary>
public record EdgarMetrics
{
    // ── Profitability ─────────────────────────────────────────────────────────────

    /// <summary>Gross profit / revenue, latest annual 10-K filing.</summary>
    public double? GrossMarginLatest { get; init; }

    /// <summary>Net income / revenue, latest annual 10-K filing.</summary>
    public double? NetMarginLatest { get; init; }

    /// <summary>
    /// Return on equity (net income TTM / stockholders' equity).
    /// Stored as a fraction (0.25 = 25%).
    /// </summary>
    public double? RoeTtm { get; init; }

    // ── Cash flow quality ─────────────────────────────────────────────────────────

    /// <summary>
    /// Free cash flow margin: (operating cash flow − capex) / revenue, latest annual.
    /// Null when capex or OCF not available in EDGAR filings.
    /// </summary>
    public double? FcfMarginLatest { get; init; }

    /// <summary>
    /// Earnings quality ratio: operating cash flow / net income, latest annual.
    /// > 1.0 = cash-backed earnings (Sloan 1996 accruals signal).
    /// &lt; 0.7 = accruals risk — earnings may not be collectable.
    /// </summary>
    public double? OcfNiRatio { get; init; }

    /// <summary>
    /// OLS slope of FCF margin over the last 8 quarterly periods (oldest → newest).
    /// Positive = FCF margin improving; negative = deteriorating.
    /// Null when fewer than 4 quarters available.
    /// </summary>
    public double? FcfMarginSlope8Q { get; init; }

    // ── Growth (actual filed, not estimates) ──────────────────────────────────────

    /// <summary>
    /// 5-year revenue compound annual growth rate: ((R_t / R_{t-5})^(1/5)) − 1.
    /// Null when fewer than 5 annual filings available.
    /// </summary>
    public double? RevenueCagr5Y { get; init; }

    /// <summary>
    /// 3-year revenue CAGR — fallback for companies with fewer than 5 annual filings
    /// (e.g. recent IPOs, SPAC mergers). Used in scoring when <see cref="RevenueCagr5Y"/> is null.
    /// </summary>
    public double? RevenueCagr3Y { get; init; }

    /// <summary>
    /// 5-year EPS diluted compound annual growth rate.
    /// Null when fewer than 5 annual EPS filings available.
    /// </summary>
    public double? EpsCagr5Y { get; init; }

    /// <summary>
    /// 3-year EPS diluted CAGR — fallback for companies with fewer than 5 annual filings.
    /// Used in scoring when <see cref="EpsCagr5Y"/> is null.
    /// </summary>
    public double? EpsCagr3Y { get; init; }

    // ── Balance sheet health ──────────────────────────────────────────────────────

    /// <summary>
    /// Year-over-year change in net debt (long-term debt − cash and equivalents).
    /// Expressed as a fraction of prior-year net debt.
    /// Negative = net debt decreasing = improving.
    /// Null when debt or cash data unavailable.
    /// </summary>
    public double? DebtTrend { get; init; }

    /// <summary>
    /// Research and development expense / revenue, latest annual.
    /// Positive signal for technology and pharmaceutical moat investment.
    /// Null for companies that do not file R&D separately.
    /// </summary>
    public double? RdToRevenue { get; init; }

    /// <summary>
    /// Piotroski F-score (0–9): profitability + leverage + efficiency checklist.
    /// Computed from available EDGAR concepts.
    /// Higher = stronger balance sheet improvement signal.
    /// Null when fewer than 3 of the 9 components can be computed.
    /// </summary>
    public int? PiotroskiScore { get; init; }

    // ── New Foundation leaves ─────────────────────────────────────────────────────

    /// <summary>
    /// OLS slope of gross margin over the last 5 annual 10-K filings (oldest → newest).
    /// Positive = moat widening; negative = pricing power deteriorating.
    /// Null when fewer than 3 annual filings are available.
    /// </summary>
    public double? GrossMarginTrend { get; init; }

    /// <summary>
    /// Interest coverage ratio: operating income (EBIT) / interest expense, latest annual.
    /// &gt; 3× = comfortable; &gt; 10× = exceptional; &lt; 1.5× = distressed debt service.
    /// Null when either concept is unavailable or interest expense is zero.
    /// </summary>
    public double? InterestCoverage { get; init; }

    // ── Untapped EDGAR signals ────────────────────────────────────────────────────

    /// <summary>
    /// SBC-adjusted free cash flow margin: (OCF − CapEx − SBC) / Revenue.
    /// More conservative than <see cref="FcfMarginLatest"/> for tech companies
    /// that fund growth via stock-based compensation (dilution cost).
    /// Null when SBC, OCF, CapEx, or Revenue is unavailable.
    /// </summary>
    public double? SbcAdjustedFcfMargin { get; init; }

    /// <summary>
    /// Year-over-year change in weighted-average diluted shares outstanding.
    /// Expressed as a fraction: 0.03 = 3% dilution; −0.02 = 2% buyback.
    /// Negative = shareholder-friendly capital allocation.
    /// Null when fewer than 2 annual filings report share count.
    /// </summary>
    public double? DilutionRate { get; init; }

    /// <summary>
    /// OLS slope of SGA/Revenue over the last 5 annual 10-K filings (oldest → newest).
    /// Negative = improving operating leverage (fixed costs amortised over growing revenue).
    /// Positive = SGA growing faster than revenue (loss of scale efficiency).
    /// Null when fewer than 3 annual filings have both SGA and revenue.
    /// </summary>
    public double? SgaToRevenueTrend { get; init; }

    // ── Quarterly trend metrics ───────────────────────────────────────────────────

    /// <summary>
    /// OLS slope of net margin (NI/Revenue) over the last 8 quarterly periods.
    /// Positive = margin expanding between annual filings.
    /// More responsive than <see cref="NetMarginLatest"/> which updates only annually.
    /// Null when fewer than 4 quarters have both NI and revenue.
    /// </summary>
    public double? NetMarginSlope8Q { get; init; }

    /// <summary>
    /// OLS slope of YoY quarterly revenue growth rates over 6 quarters.
    /// Positive = growth accelerating (inflection point); negative = decelerating.
    /// Catches momentum shifts 2-3 quarters before annual CAGR moves.
    /// Null when fewer than 8 quarterly revenue records exist (need 4 for YoY + 4 growth rates).
    /// </summary>
    public double? RevenueGrowthAcceleration6Q { get; init; }

    /// <summary>
    /// OLS slope of quarterly ROE (NI/Equity) over 6 quarters.
    /// Positive = capital efficiency improving (cyclical turn or scale economies).
    /// Negative = returns deteriorating despite potentially flat annual ROE.
    /// Null when fewer than 4 quarters have both NI and equity.
    /// </summary>
    public double? QuarterlyRoeTrend6Q { get; init; }

    // ── EPS curve shape metrics (E-22) ────────────────────────────────────────────

    /// <summary>
    /// OLS slope of quarterly diluted EPS over the last 8 quarters, normalised by
    /// the mean absolute EPS across the window. Expressed as fractional growth per quarter:
    /// 0.05 = EPS growing at ~5% per quarter. Scale-invariant — works for $0.50 and $50 EPS alike.
    /// Null when fewer than 4 quarters of EPS data are filed.
    /// </summary>
    public double? EpsCurveSlope8Q { get; init; }

    /// <summary>
    /// R² (coefficient of determination) of the EPS OLS fit over 8 quarters.
    /// Measures how smooth/consistent the EPS trajectory is:
    /// R² ≥ 0.85 = very smooth upward curve (MSFT-like compounder).
    /// R² 0.50–0.84 = upward but volatile (cyclical or lumpy earnings).
    /// R² &lt; 0.50 = no clear trend (erratic or flat).
    /// Null when <see cref="EpsCurveSlope8Q"/> is null.
    /// </summary>
    public double? EpsCurveR2 { get; init; }

    /// <summary>
    /// YoY EPS growth rate for the most recent quarter: (EPS_Q − EPS_Q-4) / |EPS_Q-4|.
    /// Expressed as a fraction (0.25 = 25% growth). Uses filed EDGAR EPS, not estimates.
    /// Null when the current or year-ago quarter is missing or year-ago EPS is zero.
    /// </summary>
    public double? EpsYoYGrowthLatest { get; init; }
}
