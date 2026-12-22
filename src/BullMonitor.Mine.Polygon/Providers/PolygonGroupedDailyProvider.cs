using System.Text.Json;
using BullMonitor.Common.Enums;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Providers;
using BullMonitor.Mine.Polygon.Dtos;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BullMonitor.Mine.Polygon.Providers;

/// <summary>
/// Fetches grouped daily OHLCV bars for all US stocks in a single API call.
/// Endpoint: <c>GET /v2/aggs/grouped/locale/us/market/stocks/{date}?apiKey=xxx</c>
/// Rate limiting is handled by <see cref="ExternalDataProviderBase{TOptions}.EnforceRateLimit"/>.
/// </summary>
internal sealed class PolygonGroupedDailyProvider : ExternalDataProviderBase<PolygonOptions>, IPolygonGroupedDailyProvider
{
    internal const string ClientName = "Polygon";

    public PolygonGroupedDailyProvider(
        IHttpClientFactory httpClientFactory,
        IOptions<PolygonOptions> options,
        ILogger<PolygonGroupedDailyProvider> logger)
        : base(httpClientFactory, options, logger)
    { }

    public override ProviderName ProviderName => ProviderName.Polygon;

    /// <summary>
    /// Polygon uses single-letter JSON keys where case matters ("T" = ticker, "t" = timestamp).
    /// Case-insensitive deserialization causes a collision, so we use the default case-sensitive options.
    /// </summary>
    protected override JsonSerializerOptions JsonOptions { get; } = new();

    /// <inheritdoc />
    public async Task<PolygonGroupedDailyResult?> GetGroupedDaily(
        DateOnly date,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(Options.ApiKey))
        {
            Logger.LogWarning("Polygon API key is not configured — skipping grouped daily fetch");
            return null;
        }

        var dateStr = date.ToString("yyyy-MM-dd");
        var url = $"v2/aggs/grouped/locale/us/market/stocks/{dateStr}?adjusted=true&apiKey={Options.ApiKey}";

        Logger.LogInformation("Fetching Polygon grouped daily bars for {Date}", dateStr);

        try
        {
            await EnforceRateLimit(cancellationToken);

            using var client = _httpClientFactory.CreateClient(ClientName);
            client.BaseAddress = new Uri(Options.BaseUrl);

            var result = await FetchJsonAsync<PolygonGroupedDailyResponse>(client, url, dateStr, cancellationToken);

            if (!result.IsSuccess)
            {
                if (result.ErrorMessage is "HTTP 403")
                {
                    Logger.LogWarning("Polygon denied grouped daily access for {Date}", dateStr);
                    return new PolygonGroupedDailyResult { Date = date, IsForbidden = true };
                }

                Logger.LogWarning(
                    "Polygon grouped daily failed for {Date}: {Error}",
                    dateStr, result.ErrorMessage ?? "unknown error");
                return null;
            }

            if (result.Result is { Status: "OK", QueryCount: 0, ResultsCount: 0 }
                && (result.Result.Results is null || result.Result.Results.Count == 0))
            {
                Logger.LogInformation("Polygon grouped daily returned no market session for {Date}", dateStr);
                return new PolygonGroupedDailyResult { Date = date };
            }

            if (result.Result is not { Status: "OK", Results.Count: > 0 }
                || (result.Result.ResultsCount.HasValue && result.Result.ResultsCount != result.Result.Results.Count))
            {
                Logger.LogWarning(
                    "Polygon grouped daily returned an invalid response for {Date} (status: {Status}, queryCount: {QueryCount}, resultsCount: {ResultsCount})",
                    dateStr, result.Result?.Status ?? "null", result.Result?.QueryCount, result.Result?.ResultsCount);
                return null;
            }

            var bars = new Dictionary<string, StockPriceData>(result.Result.Results.Count, StringComparer.OrdinalIgnoreCase);
            var invalidBars = 0;

            foreach (var bar in result.Result.Results)
            {
                if (string.IsNullOrWhiteSpace(bar.Ticker) || bar.Close <= 0)
                {
                    invalidBars++;
                    continue;
                }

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

            if (invalidBars > 0)
                Logger.LogWarning("Polygon grouped daily for {Date} contained {Count} invalid bars", dateStr, invalidBars);
            if (bars.Count == 0)
            {
                Logger.LogWarning("Polygon grouped daily for {Date} contained no usable bars", dateStr);
                return null;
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
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Error fetching Polygon grouped daily for {Date}", dateStr);
            return null;
        }
    }
}
