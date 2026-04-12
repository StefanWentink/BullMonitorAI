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

            var insiderTask = FetchInsiderTransactions(symbol, cancellationToken);
            var shortInterestTask = FetchStatistics(symbol, cancellationToken);
            var extendedTechnicalTask = FetchTechnicalAnalysis(symbol, cancellationToken);
            var earningsCalendarTask = FetchEarningsCalendar(symbol, cancellationToken);
            var hedgeFundActivityTask = FetchHedgeFunds(symbol, cancellationToken);
            var dividendsTask = FetchDividends(symbol, cancellationToken);
            var optionsActivityTask = FetchOptionsActivity(symbol, cancellationToken);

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

            var (insiderActivity, insiderRecords) = await insiderTask;
            var shortInterest = await shortInterestTask;
            var extendedTechnical = await extendedTechnicalTask;
            var earningsCalendar = await earningsCalendarTask;
            var hedgeFundActivity = await hedgeFundActivityTask;
            var dividends = await dividendsTask;
            var optionsActivity = await optionsActivityTask;

            // Overlay RSI / MACD / Bollinger from the dedicated endpoint onto the base snapshot
            technical = technical.MergeExtended(extendedTechnical);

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
                    InsiderActivity = insiderActivity,
                    InsiderTransactions = insiderRecords,
                    ShortInterest = shortInterest,
                    EarningsCalendar = earningsCalendar,
                    HedgeFundActivity = hedgeFundActivity,
                    Dividends = dividends,
                    OptionsActivity = optionsActivity is not null ? [optionsActivity] : [],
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
    /// Data is in models.ratings[] with action="informativeBuy"/"informativeSell".
    /// Expert info (name/role) resolved from models.experts[] via expert.uid.
    /// </summary>
    private async Task<(InsiderActivityData? Activity, List<InsiderTransactionRecord> Records)> FetchInsiderTransactions(
        string symbol,
        CancellationToken cancellationToken)
    {
        var result = await FetchPayloadModels(symbol, "stock-insider-trading", cancellationToken);
        if (!result.IsSuccess) return (null, []);

        var ratings = result.Result?.Ratings?
            .Where(r => IsInsiderAction(r.Action))
            .ToList();

        var experts = result.Result?.Experts?
            .Where(e => e.Uid is not null)
            .ToDictionary(e => e.Uid!, e => e)
            ?? [];

        return (
            ratings.ToInsiderActivityData(symbol, experts),
            ratings.ToInsiderTransactionRecords(symbol, experts)
        );
    }

    private static bool IsInsiderAction(string? action)
        => action is "informativeBuy" or "informativeSell";

    /// <summary>
    /// Fetches financial ratios and margin data from the stock-statistics tab.
    /// Data is at models.stocks[n].financial.ttm.ratios.
    /// Note: Short interest is NOT available in this endpoint.
    /// Returns null (non-fatal) when the tab is unavailable for this symbol.
    /// </summary>
    private async Task<ShortInterestData?> FetchStatistics(
        string symbol,
        CancellationToken cancellationToken)
    {
        var result = await FetchPayloadModels(symbol, "stock-statistics", cancellationToken);
        if (!result.IsSuccess) return null;

        var stock = result.Result?.Stocks?
            .FirstOrDefault(s => string.Equals(s.Ticker, symbol, StringComparison.OrdinalIgnoreCase));

        var ratios = stock?.Financial?.Ttm?.Ratios;
        if (ratios is null) return null;

        return new ShortInterestData
        {
            Symbol           = symbol,
            GrossMargin      = ratios.GrossMargin,
            OperatingMargin  = ratios.OperatingMargin,
            NetMargin        = ratios.NetMargin,
            DebtToEquity     = ratios.DebtToEquity,
            CurrentRatio     = ratios.CurrentRatio,
            ReturnOnAssets   = ratios.ReturnOnAssets,
        };
    }

    /// <summary>
    /// Fetches extended technical indicators (RSI, MACD, moving averages) from stock-technical-analysis.
    /// Data is at models.stocks_extra[n].technical.day.
    /// Returns null (non-fatal) when unavailable; base technical data from stock-aianalyst is used.
    /// </summary>
    private async Task<TipRanksStockExtraTechnicalDayDto?> FetchTechnicalAnalysis(
        string symbol,
        CancellationToken cancellationToken)
    {
        var result = await FetchPayloadModels(symbol, "stock-technical-analysis", cancellationToken);
        if (!result.IsSuccess) return null;

        return result.Result?.StocksExtra?
            .FirstOrDefault(s => string.Equals(s.Ticker, symbol, StringComparison.OrdinalIgnoreCase))
            ?.Technical?.Day;
    }

    /// <summary>
    /// Fetches quarterly EPS / revenue history from stock-earnings-calendar.
    /// Data is at models.stocks_earnings[n] where _id == ticker.
    /// </summary>
    private async Task<List<EarningsRecordData>> FetchEarningsCalendar(
        string symbol,
        CancellationToken cancellationToken)
    {
        var result = await FetchPayloadModels(symbol, "stock-earnings-calendar", cancellationToken);
        if (!result.IsSuccess) return [];

        var entries = result.Result?.StocksEarnings?
            .FirstOrDefault(s => string.Equals(s.Id, symbol, StringComparison.OrdinalIgnoreCase))
            ?.List;

        return entries.ToEarningsCalendar(symbol);
    }

    /// <summary>
    /// Fetches quarterly hedge-fund holding trend from stock-hedge-funds.
    /// Data is at models.stocks_extra[n].hedgeFunds.holding[].
    /// </summary>
    private async Task<List<HedgeFundActivityData>> FetchHedgeFunds(
        string symbol,
        CancellationToken cancellationToken)
    {
        var result = await FetchPayloadModels(symbol, "stock-hedge-funds", cancellationToken);
        if (!result.IsSuccess) return [];

        var hedgeFunds = result.Result?.StocksExtra?
            .FirstOrDefault(s => string.Equals(s.Ticker, symbol, StringComparison.OrdinalIgnoreCase))
            ?.HedgeFunds;

        return hedgeFunds.ToHedgeFundActivity(symbol);
    }

    /// <summary>
    /// Fetches dividend payment history from stock-dividends.
    /// Data is at models.stocks_dividends[n] where _id == ticker.
    /// </summary>
    private async Task<List<DividendData>> FetchDividends(
        string symbol,
        CancellationToken cancellationToken)
    {
        var result = await FetchPayloadModels(symbol, "stock-dividends", cancellationToken);
        if (!result.IsSuccess) return [];

        var entries = result.Result?.StocksDividends?
            .FirstOrDefault(s => string.Equals(s.Id, symbol, StringComparison.OrdinalIgnoreCase))
            ?.List;

        return entries.ToDividends(symbol);
    }

    /// <summary>
    /// Fetches daily options put/call flow from stock-option-activity.
    /// Individual contracts at models.stocks_extra[n].options.activities.data[]
    /// are aggregated to produce call/put volumes and ratio.
    /// Returns null (non-fatal) when no activity is available.
    /// </summary>
    private async Task<OptionsActivityData?> FetchOptionsActivity(
        string symbol,
        CancellationToken cancellationToken)
    {
        var result = await FetchPayloadModels(symbol, "stock-options-activity", cancellationToken);
        if (!result.IsSuccess) return null;

        var contracts = result.Result?.StocksExtra?
            .FirstOrDefault(s => string.Equals(s.Ticker, symbol, StringComparison.OrdinalIgnoreCase))
            ?.Options?.Activities?.Data;

        return contracts.ToOptionsActivityData(symbol);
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
