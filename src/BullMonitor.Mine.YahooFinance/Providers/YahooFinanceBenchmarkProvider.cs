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

/// <summary>
/// Yahoo Finance provider for benchmark ETFs (SPY, SPDR sector ETFs, etc.).
/// Skips the quote-summary endpoint (analyst coverage) entirely — benchmark symbols
/// have no analyst ratings and the endpoint returns errors for them.
/// Only the chart endpoint is called, giving full OHLCV price history.
/// </summary>
internal sealed class YahooFinanceBenchmarkProvider
    : YahooFinanceProviderBase
    , IExternalDataProvider<ProviderResult<YahooFinanceBenchmarkData>>
{
    public YahooFinanceBenchmarkProvider(
        IHttpClientFactory httpClientFactory,
        ILogger<YahooFinanceBenchmarkProvider> logger,
        IOptions<YahooFinanceOptions> options,
        IDateTimeProvider dateTimeProvider,
        IYahooCrumbService crumbService)
        : base(httpClientFactory, logger, options, dateTimeProvider, crumbService) { }

    public Task<ProviderResult<YahooFinanceBenchmarkData>?> GetSnapshot(
        ExternalApiRequest request,
        CancellationToken cancellationToken)
        => GetSnapshot(request.Symbol, cancellationToken);

    public async Task<ProviderResult<YahooFinanceBenchmarkData>?> GetSnapshot(
        string symbol,
        CancellationToken cancellationToken)
    {
        try
        {
            Logger.LogInformation("Fetching Yahoo Finance benchmark snapshot for {Symbol}", symbol);

            if (IsInvalidSymbol(symbol))
                return ProviderResultFactory.CreateFailure<ProviderResult<YahooFinanceBenchmarkData>>(
                    symbol, ProviderName, $"Ticker '{symbol}' contains invalid characters.", isNotFound: true);

            var crumb = await CrumbService.GetCrumbAsync(cancellationToken);
            if (crumb is null)
                return ProviderResultFactory.CreateFailure<ProviderResult<YahooFinanceBenchmarkData>>(
                    symbol, ProviderName, "Failed to obtain Yahoo Finance session crumb. Check connectivity.");

            var cleanSymbol = TickerSymbolUtilities.CleanUrlTicker(symbol);

            await EnforceRateLimit(cancellationToken);
            var chartResult = await FetchChartAsync(cleanSymbol, symbol, crumb, cancellationToken);

            if (IsUnauthorized(chartResult))
                CrumbService.Invalidate();

            if (!chartResult.IsSuccess)
                return ProviderResultFactory.CreateFailure<ProviderResult<YahooFinanceBenchmarkData>>(chartResult);

            var chartData = chartResult.Result;
            var priceHistory = chartData?.ToStockPrices(symbol) ?? [];
            var latestPrice = ExtractLatestPrice(chartData, symbol);

            Logger.LogInformation(
                "Yahoo Finance benchmark snapshot for {Symbol}: {PriceCount} price points",
                symbol, priceHistory.Count);

            return new ProviderResult<YahooFinanceBenchmarkData>
            {
                Symbol = symbol,
                ProviderName = ProviderName,
                IsSuccess = true,
                Result = new YahooFinanceBenchmarkData
                {
                    LatestPrice = latestPrice,
                    PriceHistory = priceHistory,
                }
            };
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Error fetching Yahoo Finance benchmark snapshot for {Symbol}", symbol);
            return ProviderResultFactory.CreateFailure<ProviderResult<YahooFinanceBenchmarkData>>(symbol, ProviderName, ex.Message);
        }
    }

    private async Task<ProviderResult<YahooChartResult>> FetchChartAsync(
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
