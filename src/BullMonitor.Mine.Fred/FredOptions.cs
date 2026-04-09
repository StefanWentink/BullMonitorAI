using BullMonitor.Mine.Abstractions.Interfaces;

namespace BullMonitor.Mine.Fred;

/// <summary>
/// Configuration options for the St. Louis Fed FRED API.
/// Obtain a free API key at <c>https://fred.stlouisfed.org/docs/api/api_key.html</c>.
/// </summary>
public sealed class FredOptions : IExternalDataProviderOptions
{
    public const string SectionName = "Fred";

    public string BaseUrl { get; set; } = "https://api.stlouisfed.org/fred/";

    /// <summary>FRED API key. Required for all requests.</summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>Maximum requests per minute. FRED allows 120/min on the free tier.</summary>
    public int MaxRequestsPerMinute { get; set; } = 60;

    public int TimeoutSeconds { get; set; } = 30;

    public bool EnableRetry { get; set; } = true;
    public int MaxRetryAttempts { get; set; } = 3;

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(BaseUrl))
            throw new InvalidOperationException("Fred BaseUrl must be configured.");
    }
}
