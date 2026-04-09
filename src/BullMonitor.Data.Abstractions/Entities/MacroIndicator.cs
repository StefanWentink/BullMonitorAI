namespace BullMonitor.Data.Abstractions.Entities;

/// <summary>
/// One persisted observation for a FRED macro series (T10Y2Y, FEDFUNDS, VIXCLS).
/// One row per series per calendar day.
/// </summary>
public class MacroIndicator
{
    public int Id { get; set; }

    /// <summary>FRED series identifier, e.g. "T10Y2Y".</summary>
    public required string SeriesId { get; set; }

    public DateOnly Date { get; set; }
    public double? Value { get; set; }
    public DateTime CreatedAt { get; set; }
}
