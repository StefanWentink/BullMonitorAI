using BullMonitor.Mine.Abstractions.Interfaces;

namespace BullMonitor.Mine.TipRanks;

/// <summary>
/// Configuration for the legacy, undocumented TipRanks payload provider.
/// These options do not configure the official TipRanks MCP API.
/// </summary>
public sealed class TipRanksOptions : IExternalDataProviderOptions
{
    /// <summary>Base URL for TipRanks. Payload endpoints are at /stocks/{TICKER}/{tab}/payload.json.</summary>
    public string BaseUrl { get; set; } = "https://www.tipranks.com/";

    /// <summary>
    /// Optional API key for the official TipRanks API.
    /// Leave empty when using the public endpoint.
    /// </summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>
    /// Maximum requests per minute. Keep conservative to avoid 429s on the public endpoint.
    /// </summary>
    public int MaxRequestsPerMinute { get; set; } = 30;

    /// <summary>Timeout for HTTP requests in seconds.</summary>
    public int TimeoutSeconds { get; set; } = 30;

    /// <summary>Enable exponential-backoff retry on transient failures.</summary>
    public bool EnableRetry { get; set; } = true;

    /// <summary>Maximum number of retry attempts.</summary>
    public int MaxRetryAttempts { get; set; } = 3;

    /// <summary>
    /// Browser-like User-Agent required by the TipRanks public endpoint.
    /// </summary>
    public string UserAgent { get; set; } =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0.0.0 Safari/537.36";

    /// <summary>
    /// Cookie string from an active TipRanks browser session.
    /// TipRanks requires a valid session cookie to return JSON; without it the API returns a redirect or 403.
    /// Obtain by logging in at tipranks.com and copying the Cookie header from browser DevTools.
    /// </summary>
    public string Cookie { get; set; } = string.Empty;

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(BaseUrl))
            throw new InvalidOperationException("TipRanks BaseUrl must be configured.");
    }
}
