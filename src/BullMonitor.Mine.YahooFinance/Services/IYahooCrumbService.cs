using System.Net;

namespace BullMonitor.Mine.YahooFinance.Services;

/// <summary>
/// Manages the Yahoo Finance session cookie and crumb token required by all API calls.
/// Registered as a singleton so the crumb and CookieContainer are shared across all
/// providers and HTTP handler rotations — preventing redundant session requests.
/// </summary>
internal interface IYahooCrumbService
{
    /// <summary>
    /// The cookie jar shared with the YahooFinance named HttpClient.
    /// Exposed so ConfigurePrimaryHttpMessageHandler can attach it to the handler.
    /// </summary>
    CookieContainer CookieContainer { get; }

    /// <summary>
    /// Returns a valid crumb, refreshing the session when the cached value has expired.
    /// Thread-safe — concurrent callers wait on a SemaphoreSlim rather than each fetching.
    /// Returns null when the crumb cannot be obtained.
    /// </summary>
    Task<string?> GetCrumbAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Invalidates the cached crumb so the next call fetches a fresh one.
    /// Call this when an API response returns HTTP 401.
    /// </summary>
    void Invalidate();
}
