using BullMonitor.Common.Interfaces;
using BullMonitor.Common.Utilities;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Factories;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions.Requests;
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
        IYahooCrumbService crumbService)
        : base(httpClientFactory, logger, options, dateTimeProvider, crumbService) { }

    public Task<ProviderResult<YahooFinanceData>?> GetSnapshot(
        ExternalApiRequest request,
        CancellationToken cancellationToken)
        => GetSnapshot(request.Symbol, cancellationToken);

    public async Task<ProviderResult<YahooFinanceData>?> GetSnapshot(
        string symbol,
        CancellationToken cancellationToken)
    {
        try
        {
            Logger.LogInformation("Fetching Yahoo Finance snapshot for {Symbol}", symbol);

            if (IsInvalidSymbol(symbol))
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
            var chartTask = FetchChart(cleanSymbol, symbol, crumb, cancellationToken);

            var summaryResult = await quoteSummaryTask;
            var chartResult = await chartTask;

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
        var raw = await FetchJsonAsync<YahooQuoteSummaryResponse>(client, url, symbol, cancellationToken);
        if (!raw.IsSuccess)
            return ProviderResultFactory.CreateFailure<ProviderResult<YahooQuoteSummaryResult>>(raw);
        return new ProviderResult<YahooQuoteSummaryResult>
        {
            Symbol = symbol,
            ProviderName = ProviderName,
            Result = raw.Result?.QuoteSummary?.Result?.FirstOrDefault()
        };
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
        var raw = await FetchJsonAsync<YahooChartResponse>(client, url, symbol, cancellationToken);
        if (!raw.IsSuccess)
            return ProviderResultFactory.CreateFailure<ProviderResult<YahooChartResult>>(raw);
        return new ProviderResult<YahooChartResult>
        {
            Symbol = symbol,
            ProviderName = ProviderName,
            Result = raw.Result?.Chart?.Result?.FirstOrDefault()
        };
    }

    private static StockPriceData? ExtractLatestPrice(YahooChartResult? chartResult, string symbol)
    {
        if (chartResult?.Meta?.RegularMarketPrice is null)
            return null;

        return new StockPriceData
        {
            Symbol = symbol,
            Date = DateOnly.FromDateTime(DateTime.Today),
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
