using System.Net;
using Microsoft.Extensions.Logging;

namespace BullMonitor.Mine.YahooFinance.Services;

/// <summary>
/// Fetches and caches the Yahoo Finance session crumb required by every API endpoint.
/// <para>
/// The crumb is tied to session cookies held in <see cref="CookieContainer"/>.
/// The same container is shared with the named <c>YahooFinance</c> <see cref="HttpClient"/>
/// so the cookie set during <see cref="GetCrumbAsync"/> is automatically sent with every
/// subsequent API call made through the factory-managed client.
/// </para>
/// </summary>
internal sealed class YahooCrumbService : IYahooCrumbService, IDisposable
{
    // Yahoo tightened crumb rate-limits in late 2024.
    // Warming up against finance.yahoo.com (not just fc.yahoo.com) sets the A1 cookie
    // that the crumb endpoint now requires.
    private const string WarmUpUrl = "https://finance.yahoo.com";
    private const string ConsentUrl = "https://fc.yahoo.com";
    private const string CrumbUrl = "https://query2.finance.yahoo.com/v1/test/getcrumb";

    // 429 retry: up to 3 attempts, 2 s / 4 s / 8 s (+ 500 ms jitter each time).
    private const int MaxRetries = 3;
    private const int BaseRetrySeconds = 2;

    private readonly ILogger<YahooCrumbService> _logger;
    private readonly HttpClient _client;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly Random _jitter = new();

    private string? _crumb;
    private DateTimeOffset _crumbExpiry = DateTimeOffset.MinValue;

    /// <summary>
    /// The cookie jar shared with the <c>YahooFinance</c> named HttpClient.
    /// Register it via <c>ConfigurePrimaryHttpMessageHandler</c> so handler rotations
    /// do not lose the session cookies.
    /// </summary>
    public CookieContainer CookieContainer { get; } = new();

    internal YahooCrumbService(ILogger<YahooCrumbService> logger, string userAgent)
    {
        _logger = logger;

        var handler = new HttpClientHandler
        {
            CookieContainer = CookieContainer,
            UseCookies = true,
            AllowAutoRedirect = true,
        };

        // Use a realistic browser UA -- Yahoo CDN immediately rate-limits obvious bot strings.
        var browserAgent = string.IsNullOrWhiteSpace(userAgent) || userAgent.StartsWith("BullMonitor")
            ? "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/125.0.0.0 Safari/537.36"
            : userAgent;

        _client = new HttpClient(handler);
        _client.DefaultRequestHeaders.Add("User-Agent", browserAgent);
        _client.DefaultRequestHeaders.Add("Accept", "text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8");
        _client.DefaultRequestHeaders.Add("Accept-Language", "en-US,en;q=0.9");
        _client.DefaultRequestHeaders.Add("Accept-Encoding", "gzip, deflate, br");
    }

    /// <summary>
    /// Returns a valid crumb, refreshing the session when the cached value has expired.
    /// Returns <see langword="null"/> when the crumb cannot be obtained after retries.
    /// </summary>
    public async Task<string?> GetCrumbAsync(CancellationToken cancellationToken)
    {
        if (_crumb is not null && DateTimeOffset.UtcNow < _crumbExpiry)
            return _crumb;

        await _lock.WaitAsync(cancellationToken);
        try
        {
            // Double-checked locking: another thread may have refreshed while we waited.
            if (_crumb is not null && DateTimeOffset.UtcNow < _crumbExpiry)
                return _crumb;

            return await RefreshWithRetryAsync(cancellationToken);
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <summary>
    /// Invalidates the cached crumb so the next call to <see cref="GetCrumbAsync"/>
    /// fetches a fresh one. Call this when an API response returns HTTP 401.
    /// </summary>
    public void Invalidate()
    {
        _crumb = null;
        _crumbExpiry = DateTimeOffset.MinValue;
    }

    // -- Private ------------------------------------------------------------------

    private async Task<string?> RefreshWithRetryAsync(CancellationToken cancellationToken)
    {
        for (var attempt = 1; attempt <= MaxRetries; attempt++)
        {
            var crumb = await RefreshAsync(cancellationToken);
            if (crumb is not null)
                return crumb;

            if (attempt == MaxRetries)
                break;

            // Exponential backoff with jitter before next attempt.
            var delay = TimeSpan.FromSeconds(Math.Pow(BaseRetrySeconds, attempt))
                      + TimeSpan.FromMilliseconds(_jitter.Next(-500, 500));

            _logger.LogWarning(
                "Yahoo Finance crumb fetch failed (attempt {Attempt}/{Max}) -- retrying in {Delay:F1}s",
                attempt, MaxRetries, delay.TotalSeconds);

            await Task.Delay(delay, cancellationToken);
        }

        _logger.LogError(
            "Yahoo Finance crumb could not be obtained after {Max} attempts. " +
            "Check connectivity or whether Yahoo has changed their crumb endpoint.",
            MaxRetries);

        return null;
    }

    private async Task<string?> RefreshAsync(CancellationToken cancellationToken)
    {
        _logger.LogDebug("Refreshing Yahoo Finance session cookie and crumb");

        // Step 1 -- warm up against finance.yahoo.com to obtain the A1 session cookie.
        // Yahoo's crumb endpoint returns 429 without it since the late-2024 tightening.
        foreach (var warmUrl in new[] { WarmUpUrl, ConsentUrl })
        {
            try { await _client.GetAsync(warmUrl, cancellationToken); }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Yahoo Finance warm-up request to {Url} failed; continuing", warmUrl);
            }
        }

        // Step 2 -- exchange the session cookie for a crumb.
        var response = await _client.GetAsync(CrumbUrl, cancellationToken);

        if (response.StatusCode == HttpStatusCode.TooManyRequests)
        {
            // Honour Retry-After header when present; otherwise signal caller to back off.
            var retryAfter = response.Headers.RetryAfter?.Delta;
            if (retryAfter.HasValue)
            {
                _logger.LogWarning(
                    "Yahoo Finance crumb endpoint returned 429 -- honouring Retry-After {Seconds}s",
                    retryAfter.Value.TotalSeconds);
                await Task.Delay(retryAfter.Value, cancellationToken);
            }
            else
            {
                _logger.LogWarning("Yahoo Finance crumb endpoint returned 429 -- will retry with backoff");
            }
            return null;
        }

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning("Yahoo Finance crumb endpoint returned {StatusCode}", response.StatusCode);
            return null;
        }

        var crumb = (await response.Content.ReadAsStringAsync(cancellationToken)).Trim();

        if (string.IsNullOrWhiteSpace(crumb))
        {
            _logger.LogWarning("Yahoo Finance returned an empty crumb");
            return null;
        }

        _crumb = crumb;
        _crumbExpiry = DateTimeOffset.UtcNow.AddHours(1);

        _logger.LogInformation(
            "Yahoo Finance crumb refreshed (valid until {Expiry:HH:mm} UTC)", _crumbExpiry.UtcDateTime);

        return _crumb;
    }

    public void Dispose()
    {
        _client.Dispose();
        _lock.Dispose();
    }
}
