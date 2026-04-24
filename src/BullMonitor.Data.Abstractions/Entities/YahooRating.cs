using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.Abstractions.Entities;

/// <summary>
/// One Yahoo Finance analyst-consensus snapshot per stock per calendar day.
/// Captures the aggregated buy/hold/sell counts, price targets and latest
/// close as of the sync date, derived from Yahoo Finance recommendation trend data.
/// </summary>
public class YahooRating : IStockDateEntity
{
    public long Id { get; set; }
    public int StockId { get; set; }
    /// <summary>Calendar date of this rating snapshot. Stored in DB as <c>RatingDate</c>.</summary>
    public DateOnly Date { get; set; }

    // ── Consensus ──────────────────────────────────────────────────────────────
    public int BuyCount { get; set; }
    public int HoldCount { get; set; }
    public int SellCount { get; set; }
    public string? ConsensusRating { get; set; }

    // ── Price targets ──────────────────────────────────────────────────────────
    public decimal? AveragePriceTarget { get; set; }
    public decimal? HighPriceTarget { get; set; }
    public decimal? LowPriceTarget { get; set; }

    // ── Meta ───────────────────────────────────────────────────────────────────
    /// <summary>Total number of upgrade/downgrade events available from Yahoo Finance for this symbol.</summary>
    public int RatingEventCount { get; set; }
    public decimal? LatestClose { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Stock Stock { get; set; } = null!;
}
