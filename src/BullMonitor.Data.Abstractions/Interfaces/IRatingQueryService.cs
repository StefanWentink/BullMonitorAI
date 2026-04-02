namespace BullMonitor.Data.Abstractions.Interfaces;

/// <summary>
/// Detects if there is a snapdhot available for a ticker for a day.
/// </summary>
/// <typeparam name="T">Type is used as a decorator.</typeparam>
public interface IRatingQueryService<T>
{
    Task<bool> HasRatingOnOrAfter(int stockId, DateTime date, CancellationToken cancellationToken);
}
