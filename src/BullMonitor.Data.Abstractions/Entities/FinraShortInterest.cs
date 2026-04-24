using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.Abstractions.Entities;

/// <summary>
/// One FINRA <c>consolidatedShortInterest</c> record per stock per biweekly settlement date.
/// Rows are append-only; historical records are never overwritten.
/// </summary>
public class FinraShortInterest : IStockDateEntity
{
    public long Id { get; set; }
    public int StockId { get; set; }

    /// <summary>Biweekly settlement date published by FINRA (unique per stock).</summary>
    public DateOnly Date { get; set; }

    /// <summary>Calendar date on which BullMonitor synced this record.</summary>
    public DateOnly SyncDate { get; set; }

    // ── Short position ────────────────────────────────────────────────────────

    /// <summary>Shares currently held short.</summary>
    public long? CurrentShortPositionQuantity { get; set; }

    /// <summary>Shares short as of the previous settlement date.</summary>
    public long? PreviousShortPositionQuantity { get; set; }

    // ── Volume / coverage ─────────────────────────────────────────────────────

    /// <summary>Average daily share volume over the reporting period.</summary>
    public long? AverageDailyVolumeQuantity { get; set; }

    /// <summary>Days to cover = currentShortPosition ÷ averageDailyVolume. Maps to ShortRatioDays.</summary>
    public decimal? DaysToCoverQuantity { get; set; }

    // ── Change ────────────────────────────────────────────────────────────────

    /// <summary>Percent change in short position vs. the previous settlement date.</summary>
    public decimal? ChangePercent { get; set; }

    // ── Classification ────────────────────────────────────────────────────────

    /// <summary>Market class code from FINRA (e.g. "N" = NYSE, "Q" = Nasdaq).</summary>
    public string? MarketClassCode { get; set; }

    // ── Navigation ────────────────────────────────────────────────────────────

    public virtual Stock? Stock { get; set; }
}
