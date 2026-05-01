using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Factories;
using BullMonitor.Mine.Abstractions.Finviz;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions.Requests;
using BullMonitor.Mine.Finviz.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BullMonitor.Mine.Finviz.Providers;

/// <summary>
/// Fetches a live snapshot of ~72 Finviz metrics for a single stock by
/// scraping the HTML quote page at <c>finviz.com/quote.ashx?t={TICKER}</c>.
/// No authentication is required; a browser-like User-Agent and Referer are
/// sufficient to bypass basic Cloudflare bot detection.
/// </summary>
internal sealed class FinvizSnapshotProvider(
    IHttpClientFactory httpClientFactory,
    IOptions<FinvizOptions> options,
    ILogger<FinvizSnapshotProvider> logger)
    : FinvizProviderBase(httpClientFactory, options, logger)
    , IExternalDataProvider<ProviderResult<FinvizSnapshotData>>
{
    // ── IExternalDataProvider<ProviderResult<FinvizSnapshotData>> ─────────────

    public Task<ProviderResult<FinvizSnapshotData>?> GetSnapshot(
        ExternalApiRequest request,
        CancellationToken cancellationToken)
        => GetSnapshot(request.Symbol, cancellationToken);

    public async Task<ProviderResult<FinvizSnapshotData>?> GetSnapshot(
        string symbol,
        CancellationToken cancellationToken)
    {
        try
        {
            Logger.LogInformation("Fetching Finviz snapshot for {Symbol}", symbol);

            await EnforceRateLimit(cancellationToken);

            using var client = CreateClient();
            var url = $"quote.ashx?t={Uri.EscapeDataString(symbol.ToUpperInvariant())}";

            using var response = await client.GetAsync(url, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                Logger.LogWarning("Finviz returned {Status} for {Symbol}", (int)response.StatusCode, symbol);
                return ProviderResultFactory.CreateFailure<ProviderResult<FinvizSnapshotData>>(
                    symbol, ProviderName,
                    $"Finviz returned HTTP {(int)response.StatusCode} for '{symbol}'.",
                    isNotFound: response.StatusCode == System.Net.HttpStatusCode.NotFound);
            }

            var html = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!html.Contains("snapshot-td-label", StringComparison.Ordinal))
            {
                Logger.LogWarning("Finviz response for {Symbol} contained no snapshot table — possibly blocked by Cloudflare", symbol);
                return ProviderResultFactory.CreateFailure<ProviderResult<FinvizSnapshotData>>(
                    symbol, ProviderName, "Finviz snapshot table not found in response — Cloudflare may have blocked the request.");
            }

            var fields   = FinvizParsingExtensions.ParseSnapshotFields(html);
            var snapshot = fields.ToSnapshotData(symbol);

            Logger.LogInformation(
                "Finviz snapshot for {Symbol}: P/E={PE}, Analyst={Recom}, RSI={RSI}",
                symbol, snapshot.PeRatio, snapshot.AnalystRecommendation, snapshot.Rsi14);

            return new ProviderResult<FinvizSnapshotData>
            {
                Symbol       = symbol,
                ProviderName = ProviderName,
                IsSuccess    = true,
                Result       = snapshot,
            };
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Error fetching Finviz snapshot for {Symbol}", symbol);
            return ProviderResultFactory.CreateFailure<ProviderResult<FinvizSnapshotData>>(
                symbol, ProviderName, ex.Message);
        }
    }
}
