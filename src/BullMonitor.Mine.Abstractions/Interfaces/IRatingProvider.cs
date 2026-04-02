namespace BullMonitor.Mine.Abstractions.Interfaces;

/// <summary>
/// Interface for fetching stock ratings from external sources
/// </summary>
public interface IRatingProvider : IExternalDataProvider
{
    Task<RatingResult> GetRatingHistory(
        string symbol,
        DateTime? startDate,
        CancellationToken cancellationToken);

    Task<RatingConsensus?> GetCurrentConsensus(
        string symbol,
        CancellationToken cancellationToken);
}
