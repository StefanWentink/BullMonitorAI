using System.Net.Http.Json;
using System.Text.Json;
using BullMonitor.Common.Enums;
using BullMonitor.Common.Utilities;
using BullMonitor.Mine.Abstractions.Factories;
using BullMonitor.Mine.Abstractions.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BullMonitor.Mine.Abstractions.Providers;

public abstract class ExternalDataProviderBase<TOptions> : IExternalDataProvider
    where TOptions : class, IExternalDataProviderOptions
{
    // Case-insensitive by default so DTO [JsonPropertyName] attributes tolerate TipRanks mixed-case keys
    // such as "rsI_14" / "macD_12_26" without requiring the exact casing in every DTO.
    private static readonly JsonSerializerOptions _defaultJsonOptions = new() { PropertyNameCaseInsensitive = true };

    /// <summary>
    /// JSON serializer options used by <see cref="FetchJsonAsync{TDto}"/>.
    /// Override in providers where case-sensitive matching is required (e.g. Polygon: "T" vs "t").
    /// </summary>
    protected virtual JsonSerializerOptions JsonOptions => _defaultJsonOptions;

    protected readonly IHttpClientFactory _httpClientFactory;
    private readonly SemaphoreSlim _rateLimiter = new(1, 1);
    private readonly Queue<DateTime> _requestTimestamps = new();
    private DateTime _lastRequestTime;

    protected readonly TOptions Options;
    protected readonly ILogger Logger;

    protected ExternalDataProviderBase(
        IHttpClientFactory httpClientFactory,
        IOptions<TOptions> options,
        ILogger logger)
    {
        _httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));
        Logger = logger ?? throw new ArgumentNullException(nameof(logger));
        Options = options?.Value ?? throw new ArgumentNullException(nameof(options));
        Options.Validate();
    }
    public abstract ProviderName ProviderName { get; }

    protected async Task EnforceRateLimit(CancellationToken cancellationToken)
    {
        TimeSpan? waitTime = null;

        await _rateLimiter.WaitAsync(cancellationToken);

        try
        {
            var now = DateTime.UtcNow;
            var oneMinuteAgo = now.AddMinutes(-1);

            while (_requestTimestamps.Count > 0 && _requestTimestamps.Peek() < oneMinuteAgo)
                _requestTimestamps.Dequeue();

            if (_requestTimestamps.Count >= Options.MaxRequestsPerMinute)
            {
                var oldestRequest = _requestTimestamps.Peek();
                var delay = oldestRequest.AddMinutes(1) - now;
                if (delay > TimeSpan.Zero)
                    waitTime = delay;
            }
            else if (Options.MaxRequestsPerMinute < 60 && _lastRequestTime != default)
            {
                // Even-spacing: distribute requests evenly across the minute window
                // instead of bursting all MaxRequestsPerMinute at once.
                // Only applied when rate limit is under 60/min — at higher rates the
                // sliding-window check above is sufficient and spacing adds latency.
                // e.g. MaxRequestsPerMinute=4 → min 15s between requests.
                var minInterval = TimeSpan.FromMinutes(1.0 / Options.MaxRequestsPerMinute);
                var sinceLast = now - _lastRequestTime;
                if (sinceLast < minInterval)
                    waitTime = minInterval - sinceLast;
            }

            _lastRequestTime = now;
            _requestTimestamps.Enqueue(now);
        }
        finally
        {
            // Release before waiting so other callers are not blocked during the delay.
            _rateLimiter.Release();
        }

        if (waitTime.HasValue)
        {
            Logger.LogDebug(
                "{Provider} rate limiting — waiting {WaitMs:F0} ms before next request",
                ProviderName, waitTime.Value.TotalMilliseconds);
            await Task.Delay(waitTime.Value, cancellationToken);
        }
    }

    /// <summary>
    /// Executes a GET request and deserialises the JSON response body into <typeparamref name="TDto"/>.
    /// Handles non-success status codes (Warning log + CreateFailure) and JSON parse errors
    /// (Error log + CreateFailure) so every sub-fetch helper reduces to 2–3 lines.
    /// </summary>
    protected async Task<ProviderResult<TDto>> FetchJsonAsync<TDto>(
        HttpClient client,
        string url,
        string symbol,
        CancellationToken cancellationToken)
        where TDto : class
    {
        var response = await client.GetAsync(url, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            Logger.LogWarning(
                "{Provider} returned {StatusCode} for {Symbol}",
                ProviderName, (int)response.StatusCode, symbol);

            return ProviderResultFactory.CreateFailure<ProviderResult<TDto>>(
                symbol, ProviderName,
                $"HTTP {(int)response.StatusCode}",
                isNotFound: response.StatusCode is System.Net.HttpStatusCode.NotFound
                         or System.Net.HttpStatusCode.BadRequest);
        }

        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        try
        {
            var result = JsonSerializer.Deserialize<TDto>(body, JsonOptions);

            return new ProviderResult<TDto>
            {
                Symbol = symbol,
                ProviderName = ProviderName,
                Result = result,
            };
        }
        catch (JsonException ex)
        {
            var preview = body.Length > 1000 ? body[..1000] + "… (truncated)" : body;
            Logger.LogError(
                ex,
                "{Provider} failed to deserialize {TargetType} for {Symbol}. Path: {Path}. Body preview: {Body}",
                ProviderName, typeof(TDto).Name, symbol, ex.Path, preview);
            return ProviderResultFactory.CreateFailure<ProviderResult<TDto>>(symbol, ProviderName, ex.Message);
        }
    }

    /// <summary>
    /// Returns <see langword="true"/> when <paramref name="symbol"/> contains characters
    /// (slash, space, caret) that would produce an invalid URL in a per-symbol API call.
    /// Call this at the top of every <c>GetSnapshot</c> implementation before constructing
    /// any request URL.
    /// </summary>
    protected bool IsInvalidSymbol(string symbol) =>
        TickerSymbolUtilities.IsInvalidUrlTicker(symbol);
}
