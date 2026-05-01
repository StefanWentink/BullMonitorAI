using BullMonitor.Mine.Abstractions.Interfaces;

namespace BullMonitor.Mine.Finviz;

/// <summary>
/// Configuration for the Finviz HTML quote scraper.
/// Bind from the <c>"Finviz"</c> configuration section.
/// No API key required; Finviz uses Cloudflare but accepts requests
/// that send a realistic browser User-Agent and Referer.
/// </summary>
public sealed class FinvizOptions : IExternalDataProviderOptions
{
    /// <summary>Base URL for the Finviz quote page.</summary>
    public string BaseUrl { get; set; } = "https://finviz.com/";

    /// <summary>
    /// Browser-like User-Agent required to bypass Cloudflare's basic bot detection.
    /// </summary>
    public string UserAgent { get; set; } =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0.0.0 Safari/537.36";

    /// <inheritdoc/>
    /// <remarks>
    /// Finviz is HTML scraping without an official API. Keep well below one request
    /// per second to avoid triggering Cloudflare rate limiting.
    /// </remarks>
    public int MaxRequestsPerMinute { get; set; } = 20;

    /// <inheritdoc/>
    public int TimeoutSeconds { get; set; } = 30;

    /// <inheritdoc/>
    public bool EnableRetry { get; set; } = true;

    /// <inheritdoc/>
    public int MaxRetryAttempts { get; set; } = 2;

    /// <inheritdoc/>
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(BaseUrl))
            throw new InvalidOperationException("Finviz BaseUrl must be configured.");
    }
}
