using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.Abstractions.Entities;

/// <summary>
/// Finviz live snapshot for a single stock on a single calendar day.
/// Contains ~50 of the most analytically useful fields from the 72 available on
/// the Finviz quote page. Stored once per stock per sync day (same pattern as ZacksRating).
/// Percentage fields are stored as decimal fractions (e.g. 0.0421 = 4.21%).
/// </summary>
public class FinvizSnapshot : IDailySnapshotEntity
{
    public long Id { get; set; }
    public int StockId { get; set; }

    /// <summary>Calendar date on which this snapshot was synced.</summary>
    public DateOnly Date { get; set; }

    // ── Valuation ─────────────────────────────────────────────────────────────

    public decimal? PeRatio { get; set; }
    public decimal? ForwardPeRatio { get; set; }
    public decimal? PegRatio { get; set; }
    public decimal? PriceToBook { get; set; }
    public decimal? PriceToSales { get; set; }
    public decimal? MarketCap { get; set; }

    // ── EPS growth rates (decimal fractions) ──────────────────────────────────

    public double? EpsThisYearGrowth { get; set; }
    public double? EpsNextYearGrowth { get; set; }
    public double? EpsNext5YearGrowth { get; set; }
    public double? EpsPast5YearGrowth { get; set; }
    public double? EpsYoyTtmGrowth { get; set; }
    public double? EpsQoqGrowth { get; set; }
    public double? EpsSurprisePercent { get; set; }

    // ── Revenue growth ────────────────────────────────────────────────────────

    public double? SalesYoyTtmGrowth { get; set; }
    public double? SalesQoqGrowth { get; set; }
    public double? SalesSurprisePercent { get; set; }

    // ── Profitability (decimal fractions) ─────────────────────────────────────

    public double? GrossMargin { get; set; }
    public double? OperatingMargin { get; set; }
    public double? ProfitMargin { get; set; }

    // ── Returns (decimal fractions) ───────────────────────────────────────────

    public double? ReturnOnAssets { get; set; }
    public double? ReturnOnEquity { get; set; }
    public double? ReturnOnInvestedCapital { get; set; }

    // ── Balance sheet ─────────────────────────────────────────────────────────

    public decimal? DebtToEquity { get; set; }
    public decimal? LtDebtToEquity { get; set; }
    public decimal? QuickRatio { get; set; }
    public decimal? CurrentRatio { get; set; }

    // ── Dividend ──────────────────────────────────────────────────────────────

    public double? DividendYieldTtm { get; set; }
    public double? PayoutRatio { get; set; }

    // ── Analyst ───────────────────────────────────────────────────────────────

    /// <summary>Consensus recommendation: 1.0 = Strong Buy … 5.0 = Strong Sell.</summary>
    public double? AnalystRecommendation { get; set; }
    public decimal? AnalystTargetPrice { get; set; }

    // ── Short interest (decimal fractions) ────────────────────────────────────

    public double? ShortFloat { get; set; }
    public double? ShortRatio { get; set; }
    public long? ShortInterest { get; set; }

    // ── Ownership (decimal fractions) ─────────────────────────────────────────

    public double? InsiderOwnership { get; set; }
    public double? InstitutionalOwnership { get; set; }
    public double? InsiderTransaction { get; set; }

    // ── Technical indicators ──────────────────────────────────────────────────

    public double? Beta { get; set; }
    public decimal? Atr14 { get; set; }
    public double? Rsi14 { get; set; }
    public double? Sma20Distance { get; set; }
    public double? Sma50Distance { get; set; }
    public double? Sma200Distance { get; set; }

    // ── Price / volume ────────────────────────────────────────────────────────

    public decimal? Price { get; set; }
    public double? ChangePercent { get; set; }
    public long? Volume { get; set; }
    public long? AverageVolume { get; set; }
    public double? RelativeVolume { get; set; }

    // ── 52-week range ─────────────────────────────────────────────────────────

    public decimal? FiftyTwoWeekHigh { get; set; }
    public decimal? FiftyTwoWeekLow { get; set; }
    /// <summary>Fraction below 52-week high (e.g. -0.078 = −7.8% below).</summary>
    public double? FiftyTwoWeekHighDistance { get; set; }
    /// <summary>Fraction above 52-week low (e.g. 0.804 = 80.4% above).</summary>
    public double? FiftyTwoWeekLowDistance { get; set; }

    // ── Performance (decimal fractions) ──────────────────────────────────────

    public double? PerfWeek { get; set; }
    public double? PerfMonth { get; set; }
    public double? PerfQuarter { get; set; }
    public double? PerfHalfYear { get; set; }
    public double? PerfYtd { get; set; }
    public double? PerfYear { get; set; }
    public double? Perf3Year { get; set; }
    public double? Perf5Year { get; set; }

    // ── Earnings event ────────────────────────────────────────────────────────

    /// <summary>Next earnings date string with timing, e.g. "May 20 AMC".</summary>
    public string? EarningsDate { get; set; }

    /// <summary>Parsed next earnings date derived from <see cref="EarningsDate"/>.</summary>
    public DateOnly? NextEarningsDate { get; set; }

    /// <summary>
    /// Earnings timing indicator parsed from <see cref="EarningsDate"/>.
    /// Typical values: "AMC" (after market close) or "BMO" (before market open).
    /// </summary>
    public string? EarningsDateTiming { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <inheritdoc />
    public DateOnly? LastCheckedOn { get; set; }

    public Stock Stock { get; set; } = null!;
}
