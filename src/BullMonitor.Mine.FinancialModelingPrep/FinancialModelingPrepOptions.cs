using BullMonitor.Mine.Abstractions.Interfaces;

namespace BullMonitor.Mine.FinancialModelingPrep;

/// <summary>
/// Configuration options for Financial Modeling Prep API provider
/// </summary>
public sealed class FinancialModelingPrepOptions : IExternalDataProviderOptions
{
    /// <summary>
    /// Base URL for Financial Modeling Prep API (default: https://financialmodelingprep.com/api)
    /// </summary>
    public string BaseUrl { get; set; } = "https://financialmodelingprep.com/api";

    /// <summary>
    /// API Key for Financial Modeling Prep (required for API access)
    /// Get your free API key at: https://financialmodelingprep.com/developer/docs/
    /// </summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>
    /// Maximum number of requests per minute (burst rate).
    /// Note: the free tier is capped at 100 requests per day total — not suitable for
    /// bulk operations.  Only use FMP for targeted single-symbol calls on the free plan.
    /// Starter plan: 300 req/min; Professional: 750 req/min.
    /// </summary>
    public int MaxRequestsPerMinute { get; set; } = 250;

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
    /// User agent string to identify the application
    /// </summary>
    public string UserAgent { get; set; } = "BullMonitor/1.0 (Educational Project)";

    /// <summary>
    /// Validates the configuration
    /// </summary>
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(ApiKey))
        {
            throw new InvalidOperationException(
                "Financial Modeling Prep API Key is required. " +
                "Get your free API key at: https://financialmodelingprep.com/developer/docs/");
        }

        if (MaxRequestsPerMinute <= 0)
        {
            throw new InvalidOperationException("MaxRequestsPerMinute must be greater than 0");
        }

        if (TimeoutSeconds <= 0)
        {
            throw new InvalidOperationException("TimeoutSeconds must be greater than 0");
        }
    }
}
