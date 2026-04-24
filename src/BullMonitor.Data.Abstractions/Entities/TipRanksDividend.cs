using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.Abstractions.Entities;

/// <summary>
/// One row per dividend payment from TipRanks stock-dividends.
/// Natural key: StockId + ExDate (the ex-dividend date, mapped from <c>ExDate</c>).
/// Each ex-dividend date is unique per stock.
/// </summary>
public class TipRanksDividend : IStockDateEntity
{
    public long Id { get; set; }
    public int StockId { get; set; }

    /// <summary>Ex-dividend date published by TipRanks (unique per stock). Stored in DB as <c>ExDate</c>.</summary>
    public DateOnly Date { get; set; }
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
