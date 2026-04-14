namespace BullMonitor.Mine.Abstractions.Zacks;

/// <summary>
/// Current Zacks data snapshot for a single stock, sourced from the Zacks quote feed.
/// All numeric fields are <see langword="null"/> when the feed returns "N/A" or is missing.
/// </summary>
public sealed class ZacksSnapshotData
{
    public required string Symbol { get; init; }

    // ── Rank ──────────────────────────────────────────────────────────────────

    /// <summary>Proprietary Zacks Rank: 1 = Strong Buy … 5 = Strong Sell.</summary>
    public byte? ZacksRank { get; init; }
    public string? ZacksRankText { get; init; }

    // ── Price ─────────────────────────────────────────────────────────────────

    public decimal? Last { get; init; }
    public decimal? PreviousClose { get; init; }
    public decimal? Change { get; init; }
    public decimal? ChangePercent { get; init; }
    public long? Volume { get; init; }

    // ── Valuation ─────────────────────────────────────────────────────────────

    /// <summary>Forward (next-twelve-months) P/E ratio.</summary>
    public decimal? ForwardPeRatio { get; init; }
    /// <summary>Trailing twelve-month EPS.</summary>
    public decimal? TrailingEps { get; init; }
    /// <summary>Annual dividend yield as a decimal fraction (e.g. 0.0424 = 4.24%). Zacks raw value is divided by 100 on parse.</summary>
    public decimal? DividendYield { get; init; }
    /// <summary>Market capitalisation in USD.</summary>
    public decimal? MarketCap { get; init; }

    // ── Range / risk ──────────────────────────────────────────────────────────

    public decimal? FiftyTwoWeekHigh { get; init; }
    public decimal? FiftyTwoWeekLow { get; init; }
    /// <summary>Volatility as a decimal fraction (e.g. 0.26 = 26%).</summary>
    public decimal? Volatility { get; init; }

    // ── Events ────────────────────────────────────────────────────────────────

    /// <summary>Confirmed next earnings reporting date.</summary>
    public DateOnly? NextEarningsDate { get; init; }

    // ── After hours ───────────────────────────────────────────────────────────

    public decimal? AfterHoursPrice { get; init; }
    public decimal? AfterHoursChangePercent { get; init; }
}
