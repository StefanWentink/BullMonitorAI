namespace BullMonitor.Data.Abstractions.Entities;

/// <summary>
/// One row per dividend payment from TipRanks stock-dividends.
/// Natural key: StockId + ExDate.  Each ex-dividend date is unique per stock.
/// </summary>
public class TipRanksDividend
{
    public long Id { get; set; }
    public int StockId { get; set; }

    public DateOnly ExDate { get; set; }
    public DateOnly? PayDate { get; set; }

    /// <summary>Dividend amount per share in the stock's native currency.</summary>
    public decimal? Amount { get; set; }

    /// <summary>Annualised yield at declaration time (fraction, e.g. 0.045 = 4.5%).</summary>
    public double? Yield { get; set; }

    /// <summary>"quarterly" | "annual" | "monthly" | "special".</summary>
    public string? Frequency { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Stock Stock { get; set; } = null!;
}
