using BullMonitor.Mine.Abstractions.Interfaces;

namespace BullMonitor.Mine.Zacks;

/// <summary>
/// Configuration options for the Zacks data providers.
/// </summary>
public sealed class ZacksOptions : IExternalDataProviderOptions
{
    /// <summary>Base URL for the Zacks real-time/delayed quote feed.</summary>
    public string QuoteFeedBaseUrl { get; set; } = "https://quote-feed.zacks.com/";

    /// <summary>Base URL for the Zacks chart data endpoint (EPS estimates, price history).</summary>
    public string ChartDataBaseUrl { get; set; } = "https://www.zacks.com/";

    /// <summary>Maximum requests per minute across all Zacks endpoints.</summary>
    public int MaxRequestsPerMinute { get; set; } = 20;

    /// <summary>Timeout for HTTP requests in seconds.</summary>
    public int TimeoutSeconds { get; set; } = 30;

    /// <summary>Enable exponential-backoff retry on transient failures.</summary>
    public bool EnableRetry { get; set; } = true;

    /// <summary>Maximum number of retry attempts.</summary>
    public int MaxRetryAttempts { get; set; } = 3;

    /// <summary>Browser-like User-Agent string required by the Zacks endpoints.</summary>
    public string UserAgent { get; set; } =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/136.0.0.0 Safari/537.36";

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(QuoteFeedBaseUrl))
            throw new InvalidOperationException("ZacksRank QuoteFeedBaseUrl must be configured.");
        if (string.IsNullOrWhiteSpace(ChartDataBaseUrl))
            throw new InvalidOperationException("ZacksRank ChartDataBaseUrl must be configured.");
    }
}
