using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using BullMonitor.Mine.Finra.Dtos;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BullMonitor.Mine.Finra.Providers;

/// <summary>
/// Manages Bearer-token acquisition and caching for the FINRA Query API.
/// The token is fetched once and reused until it is within 2 minutes of expiry.
/// Thread-safe double-checked lock prevents concurrent token fetches on startup.
/// </summary>
internal abstract class FinraProviderBase(
    IHttpClientFactory HttpClientFactory,
    IOptions<FinraOptions> Options,
    ILogger<FinraProviderBase> Logger)
{
    internal const string ApiClientName   = "FinraApi";
    internal const string TokenClientName = "FinraToken";

    private static readonly JsonSerializerOptions _jsonOptions = new() { PropertyNameCaseInsensitive = true };

    private string? _cachedToken;
    private DateTime _tokenExpiry = DateTime.MinValue;
    private readonly SemaphoreSlim _tokenLock = new(1, 1);

    protected FinraOptions Config => Options.Value;

    // ── Token management ──────────────────────────────────────────────────────

    protected async Task<string> GetTokenAsync(CancellationToken cancellationToken)
    {
        // Fast path — token still valid
        if (_cachedToken is not null && DateTime.UtcNow < _tokenExpiry.AddMinutes(-2))
            return _cachedToken;

        await _tokenLock.WaitAsync(cancellationToken);
        try
        {
            // Double-check after acquiring lock
            if (_cachedToken is not null && DateTime.UtcNow < _tokenExpiry.AddMinutes(-2))
                return _cachedToken;

            (_cachedToken, var expiresIn) = await FetchTokenAsync(cancellationToken);
            _tokenExpiry = DateTime.UtcNow.AddSeconds(expiresIn);
            Logger.LogDebug("FINRA Bearer token acquired, expires in {Seconds}s", expiresIn);
            return _cachedToken;
        }
        finally
        {
            _tokenLock.Release();
        }
    }

    private async Task<(string Token, int ExpiresIn)> FetchTokenAsync(CancellationToken cancellationToken)
    {
        var credentials = Convert.ToBase64String(
            Encoding.UTF8.GetBytes($"{Config.ClientId}:{Config.ClientSecret}"));

        using var request = new HttpRequestMessage(HttpMethod.Post, Config.TokenUrl);
        request.Headers.Add("Authorization", $"Basic {credentials}");

        using var client = HttpClientFactory.CreateClient(TokenClientName);
        var response = await client.SendAsync(request, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            var error = await response.Content.ReadAsStringAsync(cancellationToken);
            throw new InvalidOperationException(
                $"FINRA token request failed ({(int)response.StatusCode}): {error}");
        }

        var dto = await response.Content.ReadFromJsonAsync<FinraTokenResponseDto>(_jsonOptions, cancellationToken)
            ?? throw new InvalidOperationException("FINRA token response was empty or unparseable.");

        if (string.IsNullOrWhiteSpace(dto.AccessToken))
            throw new InvalidOperationException("FINRA token response contained no access_token.");

        return (dto.AccessToken, dto.ExpiresIn > 0 ? dto.ExpiresIn : 3600);
    }

    // ── HTTP helpers ──────────────────────────────────────────────────────────

    /// <summary>
    /// POSTs a JSON body to <paramref name="url"/> with the current Bearer token applied per-request.
    /// Content-Type is set to exactly <c>application/json</c> (FINRA rejects charset suffixes).
    /// </summary>
    protected async Task<HttpResponseMessage> PostFinraAsync(
        string url, object body, CancellationToken cancellationToken)
    {
        var token = await GetTokenAsync(cancellationToken);
        var json = JsonSerializer.Serialize(body);

        using var request = new HttpRequestMessage(HttpMethod.Post, url);
        var content = new StringContent(json, Encoding.UTF8, "application/json");
        content.Headers.ContentType!.CharSet = null;
        request.Content = content;
        request.Headers.Add("Authorization", $"Bearer {token}");

        using var client = HttpClientFactory.CreateClient(ApiClientName);
        return await client.SendAsync(request, cancellationToken);
    }
}
