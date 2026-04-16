namespace BullMonitor.Mine.Abstractions.Fred;

/// <summary>A single dated observation from a FRED macro series.</summary>
public record MacroObservationPoint(DateOnly Date, double Value);
