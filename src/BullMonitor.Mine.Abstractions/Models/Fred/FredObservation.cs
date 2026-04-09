namespace BullMonitor.Mine.Abstractions.Fred;

/// <summary>
/// A single dated observation from a FRED economic data series.
/// </summary>
public sealed class FredObservation
{
    public required string SeriesId { get; init; }
    public DateOnly Date { get; init; }
    public double? Value { get; init; }
}
