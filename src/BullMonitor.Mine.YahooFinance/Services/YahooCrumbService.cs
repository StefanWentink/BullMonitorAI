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
    private const string ConsentUrl = "https://fc.yahoo.com";
    private const string CrumbUrl   = "https://query2.finance.yahoo.com/v1/test/getcrumb";

    private readonly ILogger<YahooCrumbService> _logger;
    private readonly HttpClient _client;
    private readonly SemaphoreSlim _lock = new(1, 1);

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
            CookieContainer   = CookieContainer,
            UseCookies        = true,
            AllowAutoRedirect = true,
        };

        _client = new HttpClient(handler);
        _client.DefaultRequestHeaders.Add("User-Agent",      userAgent);
        _client.DefaultRequestHeaders.Add("Accept",          "text/html,application/json,*/*");
        _client.DefaultRequestHeaders.Add("Accept-Language", "en-US,en;q=0.9");
    }

    /// <summary>
    /// Returns a valid crumb, refreshing the session when the cached value has expired.
    /// Returns <see langword="null"/> when the crumb cannot be obtained.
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

            return await RefreshAsync(cancellationToken);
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
        _crumb       = null;
        _crumbExpiry = DateTimeOffset.MinValue;
    }

    // ── Private ───────────────────────────────────────────────────────────────

    private async Task<string?> RefreshAsync(CancellationToken cancellationToken)
    {
        _logger.LogDebug("Refreshing Yahoo Finance session cookie and crumb");

        // Step 1 – visit the consent/session endpoint so Yahoo sets the required cookies.
        try
        {
            await _client.GetAsync(ConsentUrl, cancellationToken);
        }
        catch (Exception ex)
        {
            // Non-fatal: the consent page may be geo-blocked; the crumb fetch can still succeed
            // if cookies were set in a previous session that is still valid.
            _logger.LogDebug(ex, "Yahoo Finance consent page request failed; continuing crumb fetch");
        }

        // Step 2 – exchange the session cookie for a crumb.
        var response = await _client.GetAsync(CrumbUrl, cancellationToken);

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

        _crumb       = crumb;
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
