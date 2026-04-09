using System.Net.Http.Json;
using BullMonitor.Common.Utilities;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Factories;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions.TipRanks;
using BullMonitor.Mine.TipRanks.Dtos;
using BullMonitor.Mine.TipRanks.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BullMonitor.Mine.TipRanks.Providers;

internal sealed class TipRanksRatingProvider
    : TipRanksProviderBase
    , IExternalDataProvider<ProviderResult<TipRanksData>>
{
    public TipRanksRatingProvider(
        IHttpClientFactory httpClientFactory,
        ILogger<TipRanksRatingProvider> logger,
        IOptions<TipRanksOptions> options)
        : base(httpClientFactory, options, logger) { }

    // ──────────────────────────────────────────────────────────────────────────
    // IExternalDataProvider<ProviderResult<TipRanksData>>
    // ──────────────────────────────────────────────────────────────────────────

    public async Task<ProviderResult<TipRanksData>?> GetSnapshot(
        string symbol,
        CancellationToken cancellationToken)
    {
        try
        {
            Logger.LogInformation("Fetching TipRanks snapshot for {Symbol}", symbol);

            if (TickerSymbolUtilities.IsInvalidUrlTicker(symbol))
            {
                Logger.LogWarning("TipRanks API will return null for {Symbol} with invalid character.", symbol);
                return ProviderResultFactory.CreateFailure<ProviderResult<TipRanksData>>(
                    symbol, ProviderName, $"TipRanks API will return null for {symbol} with invalid character.");
            }

            await EnforceRateLimit(cancellationToken);

            var raw = await FetchData(symbol, cancellationToken);
            if (!raw.IsSuccess)
                return ProviderResultFactory.CreateFailure<ProviderResult<TipRanksData>>(raw);

            var models = raw.Result!.Models;

            var snapshot = TipRanksSnapshotExtensions.ToSnapshotData(symbol, models);

            if (snapshot is null)
                return ProviderResultFactory.CreateFailure<ProviderResult<TipRanksData>>(symbol, ProviderName, "Failed to map TipRanks snapshot data");

            var stock = models?.Stocks?.FirstOrDefault(s => string.Equals(s.Ticker, symbol, StringComparison.OrdinalIgnoreCase));

            var latestPrice = stock?.ToLatestPrice(symbol);
            var ratingEvents = models?.ToRatingEvents(symbol, null) ?? [];
            var ratingConsensus = models?.ToRatingConsensus(symbol);
            var consensusHistory = models?.ToConsensusHistory(symbol, null) ?? [];
            var priceTargetHistory = models?.ToPriceTargetHistory(symbol, null) ?? [];
            var sentiment = stock?.NewsSentiment?.ToSentimentData(symbol);
            var smartScore = stock?.SmartScore?.ToSmartScoreData(symbol);
            var technical = stock?.Technical?.ToTechnicalData(symbol);
            var fundamentals = stock?.Fundamentals?.ToFundamentalsData(symbol);
            var bloggerSentiment = stock?.BloggerOpinions?.ToBloggerSentimentData(symbol);
            var investorActivity = stock?.InvestorActivity?.ToInvestorActivityData(symbol);
            var insiderActivity  = await FetchInsiderTransactions(symbol, cancellationToken);
            var shortInterest    = await FetchStatistics(symbol, cancellationToken);

            Logger.LogInformation(
                "TipRanks snapshot for {Symbol}: smartScore={SmartScore}, consensus={Consensus}, AI={AiScore}, sentiment={Sentiment}, {RatingCount} ratings, {PtCount} price targets",
                symbol, snapshot.SmartScore, snapshot.AllConsensus, snapshot.AiScore, snapshot.SentimentLabel,
                ratingEvents.Count, priceTargetHistory.Count);

            return new ProviderResult<TipRanksData>
            {
                Symbol = symbol,
                ProviderName = ProviderName,
                Result = new TipRanksData
                {
                    Snapshot = snapshot,
                    LatestPrice = latestPrice,
                    RatingEvents = ratingEvents,
                    RatingConsensus = ratingConsensus,
                    ConsensusHistory = consensusHistory,
                    PriceTargetHistory = priceTargetHistory,
                    Sentiment = sentiment,
                    SmartScore = smartScore,
                    Technical = technical,
                    Fundamentals = fundamentals,
                    BloggerSentiment = bloggerSentiment,
                    InvestorActivity = investorActivity,
                    InsiderActivity  = insiderActivity,
                    ShortInterest    = shortInterest,
                },
                IsSuccess = true
            };
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Error fetching TipRanks snapshot for {Symbol}", symbol);
            return ProviderResultFactory.CreateFailure<ProviderResult<TipRanksData>>(symbol, ProviderName, ex.Message);
        }
    }

    // ──────────────────────────────────────────────────────────────────────────
    // Private fetch helpers
    // ──────────────────────────────────────────────────────────────────────────

    private async Task<ProviderResult<TipRanksPayloadDto>> FetchData(
        string symbol,
        CancellationToken cancellationToken)
    {
        var result = await FetchAiAnalystModels(symbol, cancellationToken);

        if (!result.IsSuccess)
            return ProviderResultFactory.CreateFailure<ProviderResult<TipRanksPayloadDto>>(result);

        return new ProviderResult<TipRanksPayloadDto>
        {
            Symbol = symbol,
            ProviderName = ProviderName,
            Result = new TipRanksPayloadDto { Models = result.Result },
            IsSuccess = true
        };
    }

    private Task<ProviderResult<TipRanksPayloadModelsDto>> FetchAiAnalystModels(
        string symbol,
        CancellationToken cancellationToken)
        => FetchPayloadModels(symbol, "stock-aianalyst", cancellationToken);

    /// <summary>
    /// Fetches insider transactions from the stock-insider-trading tab.
    /// Returns null (non-fatal) when the tab is unavailable for this symbol.
    /// </summary>
    private async Task<InsiderActivityData?> FetchInsiderTransactions(
        string symbol,
        CancellationToken cancellationToken)
    {
        var result = await FetchPayloadModels(symbol, "stock-insider-trading", cancellationToken);
        if (!result.IsSuccess) return null;
        return result.Result?.InsiderTransactions?.ToInsiderActivityData(symbol);
    }

    /// <summary>
    /// Fetches short interest data from the stock-statistics tab.
    /// Returns null (non-fatal) when the tab is unavailable or no short interest data is present.
    /// </summary>
    private async Task<ShortInterestData?> FetchStatistics(
        string symbol,
        CancellationToken cancellationToken)
    {
        var result = await FetchPayloadModels(symbol, "stock-statistics", cancellationToken);
        if (!result.IsSuccess) return null;

        var stock = result.Result?.Stocks?
            .FirstOrDefault(s => string.Equals(s.Ticker, symbol, StringComparison.OrdinalIgnoreCase));

        var si = stock?.Statistics?.ShortInterest;
        if (si is null) return null;

        return new ShortInterestData
        {
            Symbol = symbol,
            ShortInterestPercent = si.Short,
            ShortRatioDays = si.ShortRatio,
        };
    }

    private async Task<ProviderResult<TipRanksPayloadModelsDto>> FetchPayloadModels(
        string symbol,
        string tab,
        CancellationToken cancellationToken)
    {
        using var client = CreateClient();
        // Symbol must be UPPERCASE; payload endpoints require no cookie.
        var url = $"stocks/{TickerSymbolUtilities.CleanUrlTicker(symbol)}/{tab}/payload.json";

        var response = await client.GetAsync(url, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            Logger.LogWarning(
                "TipRanks {Tab} payload returned {StatusCode} for {Symbol}",
                tab, response.StatusCode, symbol);

            var isNotFound = response.StatusCode == System.Net.HttpStatusCode.NotFound
                || response.StatusCode == System.Net.HttpStatusCode.BadRequest;

            return ProviderResultFactory.CreateFailure<ProviderResult<TipRanksPayloadModelsDto>>(
                symbol,
                ProviderName,
                $"TipRanks {tab} payload returned {response.StatusCode} for {symbol}",
                isNotFound: isNotFound);
        }

        try
        {
            var payload = await response.Content.ReadFromJsonAsync<TipRanksPayloadDto>(
                cancellationToken: cancellationToken);

            return new ProviderResult<TipRanksPayloadModelsDto>
            {
                Symbol = symbol,
                ProviderName = ProviderName,
                Result = payload?.Models
            };
        }
        catch (System.Text.Json.JsonException jsonException)
        {
            Logger.LogError(jsonException, jsonException.Message);
            return ProviderResultFactory.CreateFailure<ProviderResult<TipRanksPayloadModelsDto>>(symbol, ProviderName, jsonException.Message);
        }
    }
}
