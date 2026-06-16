using BullMonitor.Mine.Abstractions.Interfaces;

namespace BullMonitor.Mine.Edgar;

/// <summary>
/// Configuration for the SEC EDGAR public data API.
/// Bind from the <c>"Edgar"</c> configuration section.
/// No API key required; EDGAR requests a User-Agent with contact info to avoid throttling.
/// </summary>
public sealed class EdgarOptions : IExternalDataProviderOptions
{
    /// <summary>Base URL for the EDGAR data API.</summary>
    public string BaseUrl { get; set; } = "https://data.sec.gov/";

    /// <summary>
    /// URL for the company-tickers JSON file that maps tickers to CIKs.
    /// This file is ~400 KB and is cached for <see cref="CikMapCacheHours"/> hours.
    /// </summary>
    public string TickerCikMapUrl { get; set; } = "https://www.sec.gov/files/company_tickers.json";

    /// <summary>
    /// Contact information embedded in the User-Agent header as required by EDGAR.
    /// Format: "AppName/Version contact@example.com"
    /// </summary>
    public string UserAgent { get; set; } = "BullMonitor/1.0 contact@bullmonitor.local";

    /// <summary>
    /// How long (in hours) to cache the resolved ticker→CIK map.
    /// The map rarely changes; 24 hours is safe.
    /// </summary>
    public int CikMapCacheHours { get; set; } = 24;

    /// <summary>
    /// How long (in hours) to cache the full <c>companyfacts</c> payload per ticker.
    /// Fundamentals are updated quarterly; 12 hours balances freshness and API load.
    /// </summary>
    public int FundamentalsCacheHours { get; set; } = 12;

    /// <inheritdoc/>
    /// <remarks>
    /// EDGAR allows up to 10 requests/second from a single IP (= 600/minute).
    /// 480/min gives a 20% headroom against the documented limit while running
    /// at 8× the previous conservative setting of 120/min.
    /// </remarks>
    public int MaxRequestsPerMinute { get; set; } = 480;

    /// <inheritdoc/>
    public int TimeoutSeconds { get; set; } = 60;

    /// <inheritdoc/>
    public bool EnableRetry { get; set; } = true;

    /// <inheritdoc/>
    public int MaxRetryAttempts { get; set; } = 3;

    /// <inheritdoc/>
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(BaseUrl))
            throw new InvalidOperationException("Edgar BaseUrl must be configured.");
        if (string.IsNullOrWhiteSpace(UserAgent))
            throw new InvalidOperationException("Edgar UserAgent must be configured.");
    }
}
