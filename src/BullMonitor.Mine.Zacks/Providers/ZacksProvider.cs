using System.Net.Http.Json;
using System.Text.Json;
using BullMonitor.Common.Utilities;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Factories;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Mine.Zacks.Dtos;
using BullMonitor.Mine.Zacks.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BullMonitor.Mine.Zacks.Providers;

internal sealed class ZacksProvider
    : ZacksProviderBase
    , IExternalDataProvider<ProviderResult<ZacksData>>
{
    public ZacksProvider(
        IHttpClientFactory httpClientFactory,
        ILogger<ZacksProvider> logger,
        IOptions<ZacksOptions> options)
        : base(httpClientFactory, logger, options) { }

    // ── Fetch helpers ─────────────────────────────────────────────────────────

    private async Task<ProviderResult<ZacksRawData>> FetchData(string symbol, CancellationToken cancellationToken)
    {
        await EnforceRateLimit(cancellationToken);
        var quoteTask = FetchQuote(symbol, cancellationToken);

        await EnforceRateLimit(cancellationToken);
        var chartTask = FetchChartData(symbol, cancellationToken);

        await Task.WhenAll(quoteTask, chartTask);

        var quoteResult = quoteTask.Result;
        var chartResult = chartTask.Result;

        if (!quoteResult.IsSuccess && !chartResult.IsSuccess)
            return ProviderResultFactory.MergeFailure<ProviderResult<ZacksRawData>>(quoteResult, chartResult);

        return new ProviderResult<ZacksRawData>
        {
            Symbol = symbol,
            ProviderName = ProviderName,
            Result = new ZacksRawData
            {
                Quote = quoteResult.Result,
                Chart = chartResult.Result
            },
            IsSuccess = true
        };
    }

    private async Task<ProviderResult<ZacksQuoteEntryDto>> FetchQuote(string symbol, CancellationToken cancellationToken)
    {
        if (TickerSymbolUtilities.IsInvalidUrlTicker(symbol))
        {
            Logger.LogWarning("Zacks API will return null for {Symbol} with invalid character.", symbol);
            return ProviderResultFactory.CreateFailure<ProviderResult<ZacksQuoteEntryDto>>(
                symbol, ProviderName, $"Zacks API will return null for {symbol} with invalid character.");
        }

        using var client = CreateQuoteFeedClient();
        var url = $"index.php?t={TickerSymbolUtilities.CleanUrlTicker(symbol)}";

        var response = await client.GetAsync(url, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            Logger.LogWarning("Zacks quote feed returned {StatusCode} for {Symbol}", response.StatusCode, symbol);
            return ProviderResultFactory.CreateFailure<ProviderResult<ZacksQuoteEntryDto>>(
                symbol, ProviderName,
                $"Zacks quote feed returned {response.StatusCode} for {symbol}",
                isNotFound: response.StatusCode == System.Net.HttpStatusCode.NotFound);
        }

        try
        {
            var feed = await response.Content.ReadFromJsonAsync<Dictionary<string, ZacksQuoteEntryDto>>(
                cancellationToken: cancellationToken);

            return new ProviderResult<ZacksQuoteEntryDto>
            {
                Symbol = symbol,
                ProviderName = ProviderName,
                Result = feed?.GetValueOrDefault(symbol.ToUpperInvariant())
            };
        }
        catch (JsonException jsonException)
        {
            Logger.LogError(jsonException, jsonException.Message);
            return ProviderResultFactory.CreateFailure<ProviderResult<ZacksQuoteEntryDto>>(symbol, ProviderName, jsonException.Message);
        }
    }

    private async Task<ProviderResult<ZacksChartDataDto>> FetchChartData(string symbol, CancellationToken cancellationToken)
    {
        if (TickerSymbolUtilities.IsInvalidUrlTicker(symbol))
        {
            Logger.LogWarning("Zacks API will return null for {Symbol} with invalid character.", symbol);
            return ProviderResultFactory.CreateFailure<ProviderResult<ZacksChartDataDto>>(
                symbol, ProviderName, $"Zacks API will return null for {symbol} with invalid character.");
        }

        using var client = CreateChartDataClient();
        var url = BuildChartDataPath(symbol.ToUpperInvariant());

        var response = await client.GetAsync(url, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            Logger.LogWarning("Zacks chart data returned {StatusCode} for {Symbol}", response.StatusCode, symbol);
            return ProviderResultFactory.CreateFailure<ProviderResult<ZacksChartDataDto>>(
                symbol, ProviderName,
                $"Zacks chart data returned {response.StatusCode} for {symbol}",
                isNotFound: response.StatusCode == System.Net.HttpStatusCode.NotFound);
        }

        try
        {
            var result = await response.Content.ReadFromJsonAsync<ZacksChartDataDto>(
                cancellationToken: cancellationToken);

            return new ProviderResult<ZacksChartDataDto>
            {
                Symbol = symbol,
                ProviderName = ProviderName,
                Result = result
            };
        }
        catch (JsonException jsonException)
        {
            Logger.LogError(jsonException, jsonException.Message);
            return ProviderResultFactory.CreateFailure<ProviderResult<ZacksChartDataDto>>(symbol, ProviderName, jsonException.Message);
        }
    }

    public async Task<ProviderResult<ZacksData>?> GetSnapshot(
        string symbol,
        CancellationToken cancellationToken)
    {
        try
        {
            Logger.LogInformation("Fetching Zacks snapshot for {Symbol}", symbol);

            var raw = await FetchData(symbol, cancellationToken);
            if (!raw.IsSuccess)
            {
                Logger.LogWarning("No data returned from Zacks for {Symbol}", symbol);
                return ProviderResultFactory.CreateFailure<ProviderResult<ZacksData>>(raw);
            }

            var snapshot = raw.Result?.Quote?.ToSnapshotData(symbol);
            if (snapshot is null)
                return ProviderResultFactory.CreateFailure<ProviderResult<ZacksData>>(symbol, ProviderName, "No data returned from Zacks quote feed", isNotFound: true);

            var latestPrice = raw.Result?.Quote?.ToLatestPrice(symbol);
            var priceHistory = raw.Result?.Chart?.ToPriceHistory(symbol, DateTime.MinValue, DateTime.MaxValue) ?? [];
            var ratingConsensus = raw.Result?.Quote?.ToRatingConsensus(symbol);
            var ratingEvent = raw.Result?.Quote?.ToRatingEvent(symbol);
            var earningsEstimate = raw.Result?.Quote?.ToEarningsEstimateResult(raw.Result.Chart, symbol, ProviderName);

            Logger.LogInformation(
                "Zacks snapshot for {Symbol}: rank={Rank}, {PriceCount} price points, {EpsYears} EPS years",
                symbol, snapshot.ZacksRank, priceHistory.Count, earningsEstimate?.ForwardEstimates.Count ?? 0);

            return new ProviderResult<ZacksData>
            {
                Symbol = symbol,
                ProviderName = ProviderName,
                Result = new ZacksData
                {
                    Snapshot = snapshot,
                    LatestPrice = latestPrice,
                    PriceHistory = priceHistory,
                    RatingConsensus = ratingConsensus,
                    RatingEvent = ratingEvent,
                    EarningsEstimate = earningsEstimate,
                },
                IsSuccess = true
            };
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Error fetching Zacks snapshot for {Symbol}", symbol);
            return ProviderResultFactory.CreateFailure<ProviderResult<ZacksData>>(symbol, ProviderName, ex.Message);
        }
    }

}
