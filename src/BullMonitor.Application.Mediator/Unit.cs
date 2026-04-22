namespace BullMonitor.Application.Mediator;

/// <summary>
/// Represents a void return type for commands that have no result.
/// </summary>
public readonly record struct Unit
{
    public static readonly Unit Value = default;
}
