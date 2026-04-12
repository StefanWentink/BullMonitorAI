namespace BullMonitor.Common.Interfaces;

/// <summary>
/// Abstracts the current UTC date/time so that consumers are easily testable.
/// </summary>
public interface IDateTimeProvider
{
    /// <summary>The current UTC instant.</summary>
    DateTimeOffset UtcNow { get; }

    /// <summary>Today's date in UTC.</summary>
    DateOnly Today { get; }

    /// <summary>
    /// The most recent completed Mon–Fri trading day strictly before today UTC.
    /// </summary>
    DateOnly MostRecentTradingDay { get; }
}
