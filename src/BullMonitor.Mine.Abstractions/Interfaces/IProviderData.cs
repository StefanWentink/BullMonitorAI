namespace BullMonitor.Mine.Abstractions.Interfaces;

/// <summary>
/// Represents a combined provider data payload that wraps a primary snapshot
/// and any additional data that implementations may store separately.
/// </summary>
public interface IProviderData<out TSnapshot> where TSnapshot : class
{
    TSnapshot? Snapshot { get; }
}
