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

    // ── Generic dataset fetcher ───────────────────────────────────────────────

    /// <summary>
    /// POSTs a single-filter FINRA Query API request for <paramref name="dataset"/>, deserialises
    /// the result array with <paramref name="mapper"/>, and returns all non-null mapped records.
    /// All HTTP-error handling and parse/count logging is centralised here so every concrete
    /// provider method reduces to a single expression-bodied delegation.
    /// </summary>
    protected async Task<IReadOnlyList<TResult>?> FetchDatasetAsync<TDto, TResult>(
        string dataset,
        string filterField,
        string filterValue,
        Func<TDto, TResult?> mapper,
        string logLabel,
        CancellationToken cancellationToken,
        string compareType = "greater")
        where TDto : class
        where TResult : class
    {
        Logger.LogInformation(
            "Fetching FINRA {Label} where {Field} {CompareType} {Value}",
            logLabel, filterField, compareType, filterValue);

        var requestBody = new
        {
            limit = 10_000,
            offset = 0,
            compareFilters = new[]
            {
                new { fieldName = filterField, compareType, fieldValue = filterValue }
            }
        };

        var response = await PostFinraAsync(
            $"{Config.BaseUrl}/data/group/{dataset}", requestBody, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            var error = await response.Content.ReadAsStringAsync(cancellationToken);
            Logger.LogWarning(
                "FINRA API returned {StatusCode} for {Label}. Body: {Body}",
                (int)response.StatusCode, logLabel, error[..Math.Min(300, error.Length)]);
            return [];
        }

        if (response.StatusCode == HttpStatusCode.NoContent)
        {
            Logger.LogWarning("FINRA API returned -No Content- for {Label}", logLabel);
            return null;
        }

        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        IReadOnlyList<TDto>? dtos = null;

        try
        {
            dtos = JsonSerializer.Deserialize<IReadOnlyList<TDto>>(body, _jsonOptions);
        }
        catch (JsonException jsonException)
        {
            Logger
                .LogError(
                    jsonException,
                    "FINRA API - Deserialize threw JsonException: {ExceptionMessage}", jsonException.Message);
        }

        if (dtos is null || dtos.Count == 0)
        {
            Logger.LogInformation(
                "FINRA returned 0 records for {Label} ({Field} {CompareType} {Value})", logLabel, filterField, compareType, filterValue);
            return [];
        }

        var results = dtos
            .Select(mapper)
            .Where(d => d is not null)
            .Select(d => d!)
            .ToList();

        Logger.LogInformation(
            "FINRA {Label}: parsed {Parsed} / {Total} records",
            logLabel, results.Count, dtos.Count);

        return results;
    }
}
