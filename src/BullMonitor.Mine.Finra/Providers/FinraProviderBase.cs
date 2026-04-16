using System.Net;
using System.Text;
using System.Text.Json;
using BullMonitor.Mine.Abstractions.Providers;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BullMonitor.Mine.Finra.Providers;

/// <summary>
/// Manages Bearer-token acquisition and caching for the FINRA Query API.
/// Extends <see cref="ExternalDataProviderBase{TOptions}"/> to inherit the shared rate-limiter,
/// <c>_httpClientFactory</c>, <c>Options</c> and <c>Logger</c> infrastructure.
/// The token is fetched once and reused until it is within 2 minutes of expiry.
/// Thread-safe double-checked lock prevents concurrent token fetches on startup.
/// </summary>
internal abstract class FinraProviderBase(
    IHttpClientFactory httpClientFactory,
    IOptions<FinraOptions> options,
    ILogger<FinraProviderBase> logger)
    : ExternalDataProviderBase<FinraOptions>(httpClientFactory, options, logger)
{
    internal const string ApiClientName = "FinraApi";
    internal const string TokenClientName = "FinraToken";

    private static readonly JsonSerializerOptions _jsonOptions = new() { PropertyNameCaseInsensitive = true };

    private string? _cachedToken;
    private DateTime _tokenExpiry = DateTime.MinValue;
    private readonly SemaphoreSlim _tokenLock = new(1, 1);

    // Options (inherited from ExternalDataProviderBase) is already FinraOptions value.
    protected FinraOptions Config => Options;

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

        using var client = _httpClientFactory.CreateClient(TokenClientName);
        var response = await client.SendAsync(request, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            var error = await response.Content.ReadAsStringAsync(cancellationToken);
            throw new InvalidOperationException(
                $"FINRA token request failed ({(int)response.StatusCode}): {error}");
        }

        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        using var doc = JsonDocument.Parse(body);
        var accessToken = doc.RootElement.TryGetProperty("access_token", out var a) ? a.GetString() : null;
        var expiresIn = 3600;
        if (doc.RootElement.TryGetProperty("expires_in", out var expiresInProperty))
        {
            var expiresInString = expiresInProperty.GetString();
            if (int.TryParse(expiresInString, out var expiresInInt))
            {
                expiresIn = expiresInInt;
            }
        }

        if (string.IsNullOrWhiteSpace(accessToken))
            throw new InvalidOperationException(
                $"FINRA token response contained no access_token. Body: {body[..Math.Min(200, body.Length)]}");

        return (accessToken, expiresIn);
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

        using var client = _httpClientFactory.CreateClient(ApiClientName);
        return await client.SendAsync(request, cancellationToken);
    }

    // ── Unified fetch ─────────────────────────────────────────────────────────

    /// <summary>
    /// Single entry point for all FINRA Query API data fetches.
    /// <list type="bullet">
    ///   <item><paramref name="compareFilters"/> — one or more typed filter entries;
    ///     build with <see cref="FinraCompareFilter.Equal"/> /
    ///     <see cref="FinraCompareFilter.GreaterThan"/>.</item>
    ///   <item><paramref name="paginate"/> <see langword="true"/> — keeps issuing requests
    ///     with an increasing <c>offset</c> until a page shorter than
    ///     <paramref name="pageSize"/> signals end-of-data (bulk downloads).</item>
    ///   <item><paramref name="paginate"/> <see langword="false"/> — single request;
    ///     returns <see langword="null"/> on 204 NoContent so the caller can distinguish
    ///     "symbol absent from FINRA" from "no records in the date window".</item>
    /// </list>
    /// </summary>
    protected async Task<IReadOnlyList<TResult>?> FetchAsync<TDto, TResult>(
        string dataset,
        IReadOnlyList<FinraCompareFilter> compareFilters,
        Func<TDto, TResult?> mapper,
        string logLabel,
        int pageSize,
        bool paginate,
        CancellationToken cancellationToken)
        where TDto : class
        where TResult : class
    {
        var all = new List<TResult>();
        var offset = 0;

        while (true)
        {
            var requestBody = new { limit = pageSize, offset, compareFilters };
            var response = await PostFinraAsync(
                $"{Config.BaseUrl}/data/group/{dataset}", requestBody, cancellationToken);

            if (response.StatusCode == HttpStatusCode.NoContent)
            {
                Logger.LogDebug("FINRA {Label}: No Content at offset {Offset}", logLabel, offset);
                // Non-paginated first call: null tells the caller the symbol is absent.
                // Paginated or mid-stream: stop and return what we have so far.
                return paginate || offset > 0 ? all : null;
            }

            if (!response.IsSuccessStatusCode)
            {
                var error = await response.Content.ReadAsStringAsync(cancellationToken);
                Logger.LogWarning(
                    "FINRA API returned {StatusCode} for {Label} at offset {Offset}. Body: {Body}",
                    (int)response.StatusCode, logLabel, offset, error[..Math.Min(300, error.Length)]);
                return all;
            }

            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            IReadOnlyList<TDto>? dtos;
            try
            {
                dtos = JsonSerializer.Deserialize<IReadOnlyList<TDto>>(body, _jsonOptions) ?? [];
            }
            catch (JsonException ex)
            {
                Logger.LogError(ex, "FINRA {Label}: deserialize error at offset {Offset}", logLabel, offset);
                return all;
            }

            if (dtos.Count == 0)
                break;

            all.AddRange(dtos.Select(mapper).Where(d => d is not null).Select(d => d!));

            Logger.LogDebug(
                "FINRA {Label}: offset {Offset} → {PageCount} records (running total: {Total})",
                logLabel, offset, dtos.Count, all.Count);

            if (!paginate || dtos.Count < pageSize)
                break;

            offset += pageSize;
        }

        Logger.LogInformation("FINRA {Label}: fetched {Total} records total", logLabel, all.Count);
        return all;
    }
}
