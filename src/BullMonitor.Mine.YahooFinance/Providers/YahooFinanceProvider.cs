using System.Net.Http.Json;
using System.Text.Json;
using BullMonitor.Common.Interfaces;
using BullMonitor.Common.Utilities;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Factories;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions.YahooFinance;
using BullMonitor.Mine.YahooFinance.Extensions;
using BullMonitor.Mine.YahooFinance.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BullMonitor.Mine.YahooFinance.Providers;

internal sealed class YahooFinanceProvider
    : YahooFinanceProviderBase
    , IExternalDataProvider<ProviderResult<YahooFinanceData>>
{
    public YahooFinanceProvider(
        IHttpClientFactory httpClientFactory,
        ILogger<YahooFinanceProvider> logger,
        IOptions<YahooFinanceOptions> options,
        IDateTimeProvider dateTimeProvider,
        YahooCrumbService crumbService)
        : base(httpClientFactory, logger, options, dateTimeProvider, crumbService) { }

    // ── IExternalDataProvider<ProviderResult<YahooFinanceData>> ───────────────

    public async Task<ProviderResult<YahooFinanceData>?> GetSnapshot(
        string symbol,
        CancellationToken cancellationToken)
    {
        try
        {
            Logger.LogInformation("Fetching Yahoo Finance snapshot for {Symbol}", symbol);

            if (TickerSymbolUtilities.IsInvalidUrlTicker(symbol))
            {
                Logger.LogWarning("Yahoo Finance API will return null for {Symbol} with invalid character.", symbol);
                return ProviderResultFactory.CreateFailure<ProviderResult<YahooFinanceData>>(
                    symbol, ProviderName, $"Ticker '{symbol}' contains invalid characters.", isNotFound: true);
            }

            var crumb = await CrumbService.GetCrumbAsync(cancellationToken);
            if (crumb is null)
                return ProviderResultFactory.CreateFailure<ProviderResult<YahooFinanceData>>(
                    symbol, ProviderName, "Failed to obtain Yahoo Finance session crumb. Check connectivity.");

            var cleanSymbol = TickerSymbolUtilities.CleanUrlTicker(symbol);

            await EnforceRateLimit(cancellationToken);
            var quoteSummaryTask = FetchQuoteSummary(cleanSymbol, symbol, crumb, cancellationToken);
            var chartTask        = FetchChart(cleanSymbol, symbol, crumb, cancellationToken);

            var summaryResult = await quoteSummaryTask;
            var chartResult   = await chartTask;

            // If either call returned 401 the crumb has expired; invalidate so
            // the next invocation automatically fetches a fresh crumb.
            if (IsUnauthorized(summaryResult) || IsUnauthorized(chartResult))
                CrumbService.Invalidate();

            if (!summaryResult.IsSuccess && !chartResult.IsSuccess)
                return ProviderResultFactory.MergeFailure<ProviderResult<YahooFinanceData>>(summaryResult, chartResult);

            var summaryData = summaryResult.Result;
            var ratingEvents = summaryData?.ToRatingEvents(symbol) ?? [];
            var ratingConsensus = summaryData?.ToRatingConsensus(symbol);

            var chartData = chartResult.Result;
            var priceHistory = chartData?.ToStockPrices(symbol) ?? [];
            var latestPrice = ExtractLatestPrice(chartData, symbol);

            Logger.LogInformation(
                "Yahoo Finance snapshot for {Symbol}: {EventCount} rating events, {PriceCount} price points, consensus={Consensus}",
                symbol, ratingEvents.Count, priceHistory.Count, ratingConsensus?.ConsensusRating);

            return new ProviderResult<YahooFinanceData>
            {
                Symbol = symbol,
                ProviderName = ProviderName,
                IsSuccess = true,
                Result = new YahooFinanceData
                {
                    Snapshot = ratingConsensus,
                    RatingEvents = ratingEvents,
                    LatestPrice = latestPrice,
                    PriceHistory = priceHistory,
                }
            };
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Error fetching Yahoo Finance snapshot for {Symbol}", symbol);
            return ProviderResultFactory.CreateFailure<ProviderResult<YahooFinanceData>>(symbol, ProviderName, ex.Message);
        }
    }

    // ── Private fetch helpers ─────────────────────────────────────────────────

    private async Task<ProviderResult<YahooQuoteSummaryResult>> FetchQuoteSummary(
        string cleanSymbol,
        string symbol,
        string crumb,
        CancellationToken cancellationToken)
    {
        using var client = CreateClient();
        var url = $"/v10/finance/quoteSummary/{cleanSymbol}"
                + $"?modules=upgradeDowngradeHistory,recommendationTrend"
                + $"&crumb={Uri.EscapeDataString(crumb)}";

        var response = await client.GetAsync(url, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            var error = await response.Content.ReadAsStringAsync(cancellationToken);
            Logger.LogWarning("Yahoo Finance quoteSummary returned {StatusCode} for {Symbol}: {Error}",
                response.StatusCode, symbol, error);
            return new ProviderResult<YahooQuoteSummaryResult>
            {
                Symbol = symbol,
                ProviderName = ProviderName,
                IsSuccess = false,
                IsNotFound = response.StatusCode == System.Net.HttpStatusCode.NotFound,
                ErrorMessage = $"HTTP {(int)response.StatusCode}: {error}"
            };
        }

        try
        {
            var yahooResponse = await response.Content.ReadFromJsonAsync<YahooQuoteSummaryResponse>(
                cancellationToken: cancellationToken);

            var result = yahooResponse?.QuoteSummary?.Result?.FirstOrDefault();

            return new ProviderResult<YahooQuoteSummaryResult>
            {
                Symbol = symbol,
                ProviderName = ProviderName,
                IsSuccess = result is not null,
                ErrorMessage = result is null ? "No data returned from Yahoo Finance quoteSummary" : null,
                Result = result
            };
        }
        catch (JsonException ex)
        {
            Logger.LogError(ex, "Error deserializing Yahoo Finance quoteSummary for {Symbol}", symbol);
            return new ProviderResult<YahooQuoteSummaryResult>
            {
                Symbol = symbol,
                ProviderName = ProviderName,
                IsSuccess = false,
                ErrorMessage = ex.Message
            };
        }
    }

    private async Task<ProviderResult<YahooChartResult>> FetchChart(
        string cleanSymbol,
        string symbol,
        string crumb,
        CancellationToken cancellationToken)
    {
        using var client = CreateClient();
        var period2 = DateTimeProvider.UtcNow.ToUnixTimeSeconds();
        var period1 = DateTimeProvider.UtcNow.AddYears(-5).ToUnixTimeSeconds();
        var url = $"/v8/finance/chart/{cleanSymbol}"
                + $"?period1={period1}&period2={period2}&interval=1d&events=history"
                + $"&crumb={Uri.EscapeDataString(crumb)}";

        var response = await client.GetAsync(url, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            var error = await response.Content.ReadAsStringAsync(cancellationToken);
            Logger.LogWarning("Yahoo Finance chart returned {StatusCode} for {Symbol}: {Error}",
                response.StatusCode, symbol, error);
            return new ProviderResult<YahooChartResult>
            {
                Symbol = symbol,
                ProviderName = ProviderName,
                IsSuccess = false,
                IsNotFound = response.StatusCode == System.Net.HttpStatusCode.NotFound,
                ErrorMessage = $"HTTP {(int)response.StatusCode}: {error}"
            };
        }

        try
        {
            var yahooResponse = await response.Content.ReadFromJsonAsync<YahooChartResponse>(
                cancellationToken: cancellationToken);

            var result = yahooResponse?.Chart?.Result?.FirstOrDefault();

            return new ProviderResult<YahooChartResult>
            {
                Symbol = symbol,
                ProviderName = ProviderName,
                IsSuccess = result is not null,
                ErrorMessage = result is null ? "No data returned from Yahoo Finance chart" : null,
                Result = result
            };
        }
        catch (JsonException ex)
        {
            Logger.LogError(ex, "Error deserializing Yahoo Finance chart for {Symbol}", symbol);
            return new ProviderResult<YahooChartResult>
            {
                Symbol = symbol,
                ProviderName = ProviderName,
                IsSuccess = false,
                ErrorMessage = ex.Message
            };
        }
    }

    private static StockPriceData? ExtractLatestPrice(YahooChartResult? chartResult, string symbol)
    {
        if (chartResult?.Meta?.RegularMarketPrice is null)
            return null;

        return new StockPriceData
        {
            Symbol = symbol,
            Date = DateTime.UtcNow.Date,
            Open = chartResult.Meta.RegularMarketPrice ?? 0,
            High = chartResult.Meta.RegularMarketPrice ?? 0,
            Low = chartResult.Meta.RegularMarketPrice ?? 0,
            Close = chartResult.Meta.RegularMarketPrice ?? 0,
            AdjustedClose = chartResult.Meta.RegularMarketPrice ?? 0,
            Volume = chartResult.Meta.RegularMarketVolume ?? 0
        };
    }

    private static bool IsUnauthorized(ProviderResult result) =>
        !result.IsSuccess && result.ErrorMessage?.StartsWith("HTTP 401", StringComparison.Ordinal) == true;
}
