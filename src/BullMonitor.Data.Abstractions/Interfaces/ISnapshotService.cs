namespace BullMonitor.Data.Abstractions.Interfaces;

/// <summary>
/// Detects if there is a snapdhot available for a ticker for a day.
/// </summary>
/// <typeparam name="T">Type is used as a decorator.</typeparam>
public interface ISnapshotService<T>
{
    Task<bool> HasSnapshotOnOrAfter(int stockId, DateTime date, CancellationToken cancellationToken);
}
