using BullMonitor.Mine.Abstractions.Interfaces;

namespace BullMonitor.Mine.YahooFinance;

/// <summary>
/// Configuration options for Yahoo Finance provider
/// </summary>
public sealed class YahooFinanceOptions : IExternalDataProviderOptions
{
    /// <summary>
    /// Base URL for Yahoo Finance API (default: https://query1.finance.yahoo.com or query2.finance.yahoo.com)
    /// </summary>
    public string BaseUrl { get; set; } = "https://query2.finance.yahoo.com";

    /// <summary>
    /// Maximum number of requests per minute. Yahoo Finance's unofficial API tolerates
    /// roughly 20–40 req/min before returning 429s.
    /// </summary>
    public int MaxRequestsPerMinute { get; set; } = 60;

    /// <summary>
    /// Timeout for HTTP requests in seconds (default: 30)
    /// </summary>
    public int TimeoutSeconds { get; set; } = 30;

    /// <summary>
    /// Enable retry policy with exponential backoff
    /// </summary>
    public bool EnableRetry { get; set; } = true;

    /// <summary>
    /// Maximum number of retry attempts
    /// </summary>
    public int MaxRetryAttempts { get; set; } = 3;

    /// <summary>
    /// Enable response caching (recommended to reduce API calls)
    /// </summary>
    public bool EnableCaching { get; set; } = true;

    /// <summary>
    /// Cache duration in minutes for price data
    /// </summary>
    public int PriceCacheDurationMinutes { get; set; } = 5;

    /// <summary>
    /// Cache duration in hours for rating data
    /// </summary>
    public int RatingCacheDurationHours { get; set; } = 24;

    /// <summary>
    /// User agent string to identify the application.
    /// Yahoo Finance requires a browser-like user agent; the default matches Chrome 124.
    /// </summary>
    public string UserAgent { get; set; } =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0.0.0 Safari/537.36";

    public void Validate()
    {
        if (MaxRequestsPerMinute <= 0)
            throw new InvalidOperationException("MaxRequestsPerMinute must be greater than 0");
        if (TimeoutSeconds <= 0)
            throw new InvalidOperationException("TimeoutSeconds must be greater than 0");
    }
}
