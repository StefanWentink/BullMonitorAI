namespace BullMonitor.Mine.Abstractions;

/// <summary>
/// Provides news sentiment data from external data sources.
/// </summary>
public interface ISentimentProvider : IExternalDataProvider
{
    Task<SentimentResult> GetSentiment(
        string symbol,
        CancellationToken cancellationToken);
}
