using System.Net.Http.Json;
using System.Text.Json;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Polygon.Dtos;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BullMonitor.Mine.Polygon.Providers;

/// <summary>
/// Fetches grouped daily OHLCV bars for all US stocks in a single API call.
/// Endpoint: <c>GET /v2/aggs/grouped/locale/us/market/stocks/{date}?apiKey=xxx</c>
/// Free tier: 5 req/min, end-of-day data available after market close (no delay).
/// </summary>
internal sealed class PolygonGroupedDailyProvider(
    IHttpClientFactory HttpClientFactory,
    IOptions<PolygonOptions> Options,
    ILogger<PolygonGroupedDailyProvider> Logger)
    : IPolygonGroupedDailyProvider
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = false
    };

    /// <inheritdoc />
    public async Task<PolygonGroupedDailyResult?> GetGroupedDaily(
        DateOnly date,
        CancellationToken cancellationToken)
    {
        var apiKey = Options.Value.ApiKey;
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            Logger.LogWarning("Polygon API key is not configured — skipping grouped daily fetch");
            return null;
        }

        var dateStr = date.ToString("yyyy-MM-dd");
        var url = $"v2/aggs/grouped/locale/us/market/stocks/{dateStr}?adjusted=true&apiKey={apiKey}";

        Logger.LogInformation("Fetching Polygon grouped daily bars for {Date}", dateStr);

        try
        {
            using var client = HttpClientFactory.CreateClient("Polygon");
            client.BaseAddress = new Uri(Options.Value.BaseUrl);

            var response = await client.GetAsync(url, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                Logger.LogWarning(
                    "Polygon grouped daily returned {StatusCode} for {Date}",
                    response.StatusCode, dateStr);
                return null;
            }

            var dto = await response.Content.ReadFromJsonAsync<PolygonGroupedDailyResponse>(JsonOptions, cancellationToken);

            if (dto?.Results is null || dto.Results.Count == 0)
            {
                Logger.LogWarning("Polygon grouped daily returned 0 results for {Date}", dateStr);
                return null;
            }

            var bars = new Dictionary<string, StockPriceData>(dto.Results.Count, StringComparer.OrdinalIgnoreCase);

            foreach (var bar in dto.Results)
            {
                if (bar.Ticker is null || bar.Close <= 0) continue;

                bars.TryAdd(bar.Ticker, new StockPriceData
                {
                    Symbol = bar.Ticker,
                    Date = date,
                    Open = (decimal)bar.Open,
                    High = (decimal)bar.High,
                    Low = (decimal)bar.Low,
                    Close = (decimal)bar.Close,
                    AdjustedClose = (decimal)bar.Close,
                    Volume = (long)bar.Volume,
                });
            }

            Logger.LogInformation(
                "Polygon grouped daily for {Date}: {Count} tickers",
                dateStr, bars.Count);

            return new PolygonGroupedDailyResult
            {
                Date = date,
                Bars = bars,
            };
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Error fetching Polygon grouped daily for {Date}", dateStr);
            return null;
        }
    }
}
