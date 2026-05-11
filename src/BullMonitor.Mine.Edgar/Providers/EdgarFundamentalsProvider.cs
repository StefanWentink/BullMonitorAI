using System.Text.Json;
using System.Text.Json.Nodes;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Edgar;
using BullMonitor.Mine.Abstractions.Factories;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions.Requests;
using BullMonitor.Mine.Edgar.Dtos;
using BullMonitor.Mine.Edgar.Extensions;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BullMonitor.Mine.Edgar.Providers;

/// <summary>
/// Fetches XBRL financial fundamentals from the SEC EDGAR public API
/// (<c>data.sec.gov/api/xbrl/companyfacts/CIK{cik}.json</c>).
/// The full ~3–5 MB payload is fetched once per company and cached for
/// <see cref="EdgarOptions.FundamentalsCacheHours"/> hours.
/// All 25 analytically relevant concepts are extracted into typed series;
/// each series contains the full history going back to the company's earliest EDGAR filing.
/// </summary>
internal sealed class EdgarFundamentalsProvider(
    IHttpClientFactory httpClientFactory,
    IDistributedCache cache,
    IOptions<EdgarOptions> options,
    ILogger<EdgarFundamentalsProvider> logger)
    : EdgarProviderBase(httpClientFactory, cache, options, logger)
    , IExternalDataProvider<ProviderResult<EdgarFundamentalsData>>
{
    private static readonly JsonSerializerOptions _json =
        new() { PropertyNameCaseInsensitive = true };

    // ── IExternalDataProvider<ProviderResult<EdgarFundamentalsData>> ──────────

    public Task<ProviderResult<EdgarFundamentalsData>?> GetSnapshot(
        ExternalApiRequest request,
        CancellationToken cancellationToken)
        => GetSnapshot(request.Symbol, cancellationToken);

    public async Task<ProviderResult<EdgarFundamentalsData>?> GetSnapshot(
        string symbol,
        CancellationToken cancellationToken)
    {
        try
        {
            Logger.LogInformation("Fetching EDGAR fundamentals for {Symbol}", symbol);

            var cik = await ResolveCikAsync(symbol, cancellationToken);
            if (cik is null)
            {
                Logger.LogWarning("EDGAR: no CIK found for {Symbol}", symbol);
                return ProviderResultFactory.CreateFailure<ProviderResult<EdgarFundamentalsData>>(
                    symbol, ProviderName, $"EDGAR has no CIK mapping for ticker '{symbol}'.", isNotFound: true);
            }

            // Try distributed cache before making a network call.
            var cacheKey = $"edgar:fundamentals:{cik}";
            var cachedJson = await Cache.GetStringAsync(cacheKey, cancellationToken);
            EdgarCompanyFactsDto? dto;

            if (cachedJson is not null)
            {
                dto = JsonSerializer.Deserialize<EdgarCompanyFactsDto>(cachedJson, _json);
            }
            else
            {
                dto = await FetchCompanyFactsAsync(symbol, cik, cacheKey, cancellationToken);
            }

            if (dto is null)
                return ProviderResultFactory.CreateFailure<ProviderResult<EdgarFundamentalsData>>(
                    symbol, ProviderName, "EDGAR companyfacts response was empty.", isNotFound: true);

            var data = dto.ToFundamentalsData(symbol);

            Logger.LogInformation(
                "EDGAR fundamentals for {Symbol} ({Entity}): Revenue={RevPts} pts, EPS={EpsPts} pts",
                symbol, data.EntityName,
                data.Revenue?.DataPoints.Count ?? 0,
                data.EpsDiluted?.DataPoints.Count ?? 0);

            return new ProviderResult<EdgarFundamentalsData>
            {
                Symbol       = symbol,
                ProviderName = ProviderName,
                IsSuccess    = true,
                Result       = data,
            };
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Error fetching EDGAR fundamentals for {Symbol}", symbol);
            return ProviderResultFactory.CreateFailure<ProviderResult<EdgarFundamentalsData>>(
                symbol, ProviderName, ex.Message);
        }
    }

    // ── Internal fetch ────────────────────────────────────────────────────────

    private async Task<EdgarCompanyFactsDto?> FetchCompanyFactsAsync(
        string symbol,
        string paddedCik,
        string cacheKey,
        CancellationToken cancellationToken)
    {
        await EnforceRateLimit(cancellationToken);

        using var client = CreateClient();
        var url = CompanyFactsUrl(paddedCik);

        Logger.LogDebug("EDGAR GET {Url}", url);
        using var resp = await client.GetAsync(url, cancellationToken);

        if (!resp.IsSuccessStatusCode)
        {
            Logger.LogWarning(
                "EDGAR companyfacts returned {Status} for {Symbol} (CIK {Cik})",
                (int)resp.StatusCode, symbol, paddedCik);
            return null;
        }

        var body = await resp.Content.ReadAsStringAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(body)) return null;

        var dto = JsonSerializer.Deserialize<EdgarCompanyFactsDto>(body, _json);
        if (dto is null) return null;

        // Cache the raw JSON to avoid re-fetching the large payload on every request.
        var expiry = new DistributedCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(Options.FundamentalsCacheHours)
        };
        await Cache.SetStringAsync(cacheKey, body, expiry, cancellationToken);

        return dto;
    }
}
