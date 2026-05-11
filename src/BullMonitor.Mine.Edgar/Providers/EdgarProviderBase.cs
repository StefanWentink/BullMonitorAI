using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using BullMonitor.Common.Enums;
using BullMonitor.Mine.Abstractions.Providers;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BullMonitor.Mine.Edgar.Providers;

/// <summary>
/// Base class for all EDGAR providers.
/// Handles:
/// <list type="bullet">
///   <item>Named HTTP client creation with required <c>User-Agent</c> and <c>Accept</c> headers.</item>
///   <item>Lazy, cached ticker→CIK resolution using <see cref="IDistributedCache"/>.</item>
///   <item>Rate limiting via the inherited <see cref="ExternalDataProviderBase{TOptions}"/> semaphore.</item>
/// </list>
/// </summary>
internal abstract class EdgarProviderBase(
    IHttpClientFactory httpClientFactory,
    IDistributedCache cache,
    IOptions<EdgarOptions> options,
    ILogger<EdgarProviderBase> logger)
    : ExternalDataProviderBase<EdgarOptions>(httpClientFactory, options, logger)
{
    internal const string ClientName = "EdgarApi";

    // Key used in IDistributedCache for the CIK lookup map.
    private const string CikMapCacheKey = "edgar:cik_map";

    protected readonly IDistributedCache Cache = cache;

    // In-process fallback for the CIK map — avoids repeated deserialization.
    private static readonly ConcurrentDictionary<string, string> _inProcessCikMap = new(StringComparer.OrdinalIgnoreCase);
    private static volatile bool _cikMapLoaded;

    public override ProviderName ProviderName => ProviderName.Edgar;

    protected HttpClient CreateClient() => _httpClientFactory.CreateClient(ClientName);

    // ── CIK resolution ────────────────────────────────────────────────────────

    /// <summary>
    /// Returns the zero-padded 10-digit CIK for <paramref name="ticker"/>,
    /// or <see langword="null"/> if the ticker is not found in the EDGAR map.
    /// The map is fetched once per <see cref="EdgarOptions.CikMapCacheHours"/> hours
    /// and cached in both <see cref="IDistributedCache"/> and an in-process dictionary.
    /// </summary>
    protected async Task<string?> ResolveCikAsync(string ticker, CancellationToken cancellationToken)
    {
        await EnsureCikMapLoadedAsync(cancellationToken);
        return _inProcessCikMap.TryGetValue(ticker, out var cik) ? cik : null;
    }

    private async Task EnsureCikMapLoadedAsync(CancellationToken cancellationToken)
    {
        if (_cikMapLoaded) return;

        // Try distributed cache first (survives across restarts in Aspire Redis setup).
        var cached = await Cache.GetStringAsync(CikMapCacheKey, cancellationToken);
        if (cached is not null)
        {
            PopulateInProcessMap(JsonDocument.Parse(cached));
            _cikMapLoaded = true;
            return;
        }

        Logger.LogInformation("Downloading EDGAR ticker→CIK map from {Url}", Options.TickerCikMapUrl);
        await EnforceRateLimit(cancellationToken);

        using var client = CreateClient();
        // Use a separate absolute URL since the map lives on www.sec.gov, not data.sec.gov.
        using var resp = await client.GetAsync(Options.TickerCikMapUrl, cancellationToken);
        resp.EnsureSuccessStatusCode();

        var body = await resp.Content.ReadAsStringAsync(cancellationToken);

        using var doc = JsonDocument.Parse(body);
        PopulateInProcessMap(doc);

        var expiry = new DistributedCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(Options.CikMapCacheHours)
        };
        await Cache.SetStringAsync(CikMapCacheKey, body, expiry, cancellationToken);
        _cikMapLoaded = true;
        Logger.LogInformation("EDGAR CIK map loaded — {Count} tickers", _inProcessCikMap.Count);
    }

    private static void PopulateInProcessMap(JsonDocument doc)
    {
        // Response shape: { "0": { "cik_str": 320193, "ticker": "AAPL", "title": "Apple Inc." }, ... }
        foreach (var entry in doc.RootElement.EnumerateObject())
        {
            if (!entry.Value.TryGetProperty("ticker", out var tickerEl)) continue;
            if (!entry.Value.TryGetProperty("cik_str", out var cikEl)) continue;

            var ticker = tickerEl.GetString();
            if (string.IsNullOrWhiteSpace(ticker)) continue;

            var cikInt = cikEl.ValueKind == JsonValueKind.Number
                ? cikEl.GetInt64()
                : long.TryParse(cikEl.GetString(), out var parsed) ? parsed : 0;
            if (cikInt == 0) continue;

            // Zero-pad to 10 digits as required by EDGAR endpoints.
            _inProcessCikMap[ticker] = cikInt.ToString("D10");
        }
    }

    // ── URL helpers ───────────────────────────────────────────────────────────

    protected static string CompanyFactsUrl(string paddedCik) =>
        $"api/xbrl/companyfacts/CIK{paddedCik}.json";

    protected static string SubmissionsUrl(string paddedCik) =>
        $"submissions/CIK{paddedCik}.json";
}
