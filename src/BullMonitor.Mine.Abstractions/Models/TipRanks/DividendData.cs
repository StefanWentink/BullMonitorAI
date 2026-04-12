namespace BullMonitor.Mine.Abstractions.TipRanks;

/// <summary>
/// A single dividend payment record from TipRanks dividend history.
/// Keyed by ex-dividend date; each payment is a permanent row.
/// </summary>
public sealed class DividendData
{
    public required string Symbol { get; init; }
    public DateOnly ExDate { get; init; }
    public DateOnly? PayDate { get; init; }

    /// <summary>Dividend amount per share in the stock's native currency.</summary>
    public decimal? Amount { get; init; }

    /// <summary>Annualised yield at the time of declaration (fraction, e.g. 0.045 = 4.5%).</summary>
    public double? Yield { get; init; }

    /// <summary>"quarterly" | "annual" | "monthly" | "special".</summary>
    public string? Frequency { get; init; }
}
