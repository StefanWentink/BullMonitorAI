using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.Abstractions.Entities;

/// <summary>
/// One aggregated FINRA <c>regShoDaily</c> record per stock per trade date.
/// Venue-level rows (B / Q / N) are summed before storage so this table has
/// at most one row per stock per calendar day.
/// Rows are append-only; historical records are never overwritten.
/// </summary>
public class FinraShortVolumeDaily : IStockDateEntity
{
    public long Id { get; set; }
    public int StockId { get; set; }

    /// <summary>Trade date published by FINRA (unique per stock).</summary>
    public DateOnly Date { get; set; }

    /// <summary>Calendar date on which BullMonitor synced this record.</summary>
    public DateOnly SyncDate { get; set; }

    // ── Volume ────────────────────────────────────────────────────────────────

    /// <summary>Total shares reported as short sales across all venues.</summary>
    public decimal ShortParQuantity { get; set; }

    /// <summary>Total shares traded (long + short) across all venues.</summary>
    public decimal TotalParQuantity { get; set; }

    // ── Derived ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Short Volume Ratio = ShortParQuantity / TotalParQuantity.
    /// Stored for query efficiency so the scoring engine can compute SVR5 / SVR20
    /// averages without recomputing the ratio per row.
    /// </summary>
    public decimal ShortVolumeRatio { get; set; }

    // ── Navigation ────────────────────────────────────────────────────────────

    public Stock Stock { get; set; } = null!;
}
