using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.Abstractions.Entities;

/// <summary>
/// One Zacks data snapshot per stock per calendar day.
/// Stored on every sync run; historical rows are never overwritten.
/// </summary>
public class ZacksRating : IStockDateEntity
{
    public long Id { get; set; }
    public int StockId { get; set; }

    /// <summary>Calendar date on which this snapshot was synced (unique per stock per day). Stored in DB as <c>SyncDate</c>.</summary>
    public DateOnly Date { get; set; }

    // ── Rank ──────────────────────────────────────────────────────────────────

    /// <summary>Proprietary Zacks Rank: 1 = Strong Buy … 5 = Strong Sell.</summary>
    public byte? ZacksRank { get; set; }
    public string? ZacksRankText { get; set; }

    // ── Price ─────────────────────────────────────────────────────────────────

    public decimal? Last { get; set; }
    public decimal? PreviousClose { get; set; }
    public decimal? Change { get; set; }
    public decimal? ChangePercent { get; set; }
    public long? Volume { get; set; }

    // ── Valuation ─────────────────────────────────────────────────────────────

    public decimal? ForwardPeRatio { get; set; }
    public decimal? TrailingEps { get; set; }
    public decimal? DividendYield { get; set; }
    public decimal? MarketCap { get; set; }

    // ── Range / risk ──────────────────────────────────────────────────────────

    public decimal? FiftyTwoWeekHigh { get; set; }
    public decimal? FiftyTwoWeekLow { get; set; }
    public decimal? Volatility { get; set; }

    // ── Earnings estimates ────────────────────────────────────────────────────

    /// <summary>Forward EPS consensus estimate for the current fiscal year.</summary>
    public decimal? EpsCurrentYearEstimate { get; set; }

    /// <summary>Forward EPS consensus estimate for the next fiscal year.</summary>
    public decimal? EpsNextYearEstimate { get; set; }

    /// <summary>Most recent quarterly EPS surprise (actual minus estimate).</summary>
    public decimal? EpsLatestSurprise { get; set; }

    // ── Events ────────────────────────────────────────────────────────────────

    public DateOnly? NextEarningsDate { get; set; }

    // ── After hours ───────────────────────────────────────────────────────────

    public decimal? AfterHoursPrice { get; set; }
    public decimal? AfterHoursChangePercent { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Stock Stock { get; set; } = null!;
}
