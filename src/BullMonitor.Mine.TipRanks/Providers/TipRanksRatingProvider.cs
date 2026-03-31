using System.Net.Http.Json;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.TipRanks.Dtos;
using BullMonitor.Mine.TipRanks.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BullMonitor.Mine.TipRanks.Providers;

internal sealed class TipRanksRatingProvider
    : TipRanksProviderBase
    , IRatingProvider
    , IPriceTargetProvider
    , ISentimentProvider
    , IExternalDataProvider<TipRanksSnapshotData>
    , IStockPriceProvider
{
    public TipRanksRatingProvider(
        IHttpClientFactory httpClientFactory,
        ILogger<TipRanksRatingProvider> logger,
        IOptions<TipRanksOptions> options)
        : base(httpClientFactory, logger, options) { }

    public async Task<RatingResult> GetRatingHistory(
        string symbol,
        DateTime? startDate,
        CancellationToken cancellationToken)
    {
        try
        {
            Logger.LogInformation("Fetching TipRanks rating history for {Symbol}", symbol);

            await EnforceRateLimit(cancellationToken);

            var models = await FetchForecastModels(symbol, cancellationToken);
            if (models is null)
                return Failure(symbol, "No data returned from TipRanks", isNotFound: true);

            var events = models.ToRatingEvents(symbol, startDate);
            var history = models.ToConsensusHistory(symbol, startDate);

            Logger.LogInformation(
                "Retrieved {Count} rating events and {HistoryCount} consensus snapshots for {Symbol}",
                events.Count, history.Count, symbol);

            return new RatingResult
            {
                Symbol = symbol,
                ProviderName = ProviderName,
                Events = events,
                ConsensusHistory = history,
                IsSuccess = true
            };
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Error fetching TipRanks rating history for {Symbol}", symbol);
            return Failure(symbol, ex.Message);
        }
    }

    public async Task<RatingConsensus?> GetCurrentConsensus(
        string symbol,
        CancellationToken cancellationToken)
    {
        try
        {
            Logger.LogInformation("Fetching TipRanks consensus for {Symbol}", symbol);

            await EnforceRateLimit(cancellationToken);

            var models = await FetchForecastModels(symbol, cancellationToken);
            var consensus = models?.ToRatingConsensus(symbol);

            if (consensus is null)
            {
                Logger.LogWarning("No consensus data returned from TipRanks for {Symbol}", symbol);
                return null;
            }

            Logger.LogInformation(
                "TipRanks consensus for {Symbol}: {Rating} (Buy: {Buy}, Hold: {Hold}, Sell: {Sell}, PT: {PT:C2}, Upside: {Up:P1})",
                symbol, consensus.ConsensusRating,
                consensus.BuyCount, consensus.HoldCount, consensus.SellCount,
                consensus.AveragePriceTarget, consensus.UpsidePercent);

            return consensus;
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Error fetching TipRanks consensus for {Symbol}", symbol);
            return null;
        }
    }

    public async Task<PriceTargetResult> GetPriceTargetHistory(
        string symbol,
        DateTime? startDate,
        CancellationToken cancellationToken)
    {
        try
        {
            Logger.LogInformation("Fetching TipRanks price target history for {Symbol}", symbol);

            await EnforceRateLimit(cancellationToken);

            var models = await FetchForecastModels(symbol, cancellationToken);
            if (models is null)
                return PriceTargetFailure(symbol, "No data returned from TipRanks", isNotFound: true);

            var history = models.ToPriceTargetHistory(symbol, startDate);

            Logger.LogInformation("Retrieved {Count} price target snapshots for {Symbol}", history.Count, symbol);

            return new PriceTargetResult
            {
                Symbol = symbol,
                ProviderName = ProviderName,
                History = history,
                IsSuccess = true
            };
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Error fetching TipRanks price target history for {Symbol}", symbol);
            return PriceTargetFailure(symbol, ex.Message);
        }
    }

    public async Task<SentimentResult> GetSentiment(
        string symbol,
        CancellationToken cancellationToken)
    {
        try
        {
            Logger.LogInformation("Fetching TipRanks sentiment for {Symbol}", symbol);

            await EnforceRateLimit(cancellationToken);

            var models = await FetchNewsModels(symbol, cancellationToken);

            var stock = models?.Stocks?.FirstOrDefault(
                s => string.Equals(s.Ticker, symbol, StringComparison.OrdinalIgnoreCase));

            if (stock?.NewsSentiment is null)
            {
                Logger.LogWarning("No sentiment data returned from TipRanks for {Symbol}", symbol);
                return SentimentFailure(symbol, "No sentiment data available");
            }

            var sentimentData = stock.NewsSentiment.ToSentimentData(symbol);

            Logger.LogInformation(
                "TipRanks sentiment for {Symbol}: {Label}, score={Score:F2}, positive={Pos:P0}, buzz={Buzz}",
                symbol, sentimentData.SentimentLabel, sentimentData.Score,
                sentimentData.PositiveRatio, sentimentData.Buzz?.ArticlesInLastWeek);

            return new SentimentResult
            {
                Symbol = symbol,
                ProviderName = ProviderName,
                Data = sentimentData,
                IsSuccess = true
            };
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Error fetching TipRanks sentiment for {Symbol}", symbol);
            return SentimentFailure(symbol, ex.Message);
        }
    }

    // ──────────────────────────────────────────────────────────────────────────
    // IStockPriceProvider
    // ──────────────────────────────────────────────────────────────────────────

    public async Task<StockPriceData?> GetLatestPrice(
        string symbol,
        CancellationToken cancellationToken)
    {
        try
        {
            Logger.LogInformation("Fetching TipRanks current price for {Symbol}", symbol);

            await EnforceRateLimit(cancellationToken);
            var models = await FetchForecastModels(symbol, cancellationToken);

            var stock = models?.Stocks?.FirstOrDefault(
                s => string.Equals(s.Ticker, symbol, StringComparison.OrdinalIgnoreCase));

            var price = stock?.ToLatestPrice(symbol);

            if (price is null)
                Logger.LogWarning("No price quote available from TipRanks for {Symbol}", symbol);

            return price;
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Error fetching TipRanks price for {Symbol}", symbol);
            return null;
        }
    }

    public async Task<StockPriceResult> GetHistoricalPrices(
        string symbol,
        DateTime startDate,
        DateTime endDate,
        CancellationToken cancellationToken)
    {
        // TipRanks only exposes the current session price — no historical OHLC series.
        // Return the current price if today falls within the requested range.
        var today = DateTime.UtcNow.Date;
        if (today < startDate.Date || today > endDate.Date)
        {
            return new StockPriceResult
            {
                Symbol = symbol,
                ProviderName = ProviderName,
                Prices = [],
                IsSuccess = true,
            };
        }

        try
        {
            await EnforceRateLimit(cancellationToken);
            var models = await FetchForecastModels(symbol, cancellationToken);
            return models.ToStockPriceResult(symbol, ProviderName);
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Error fetching TipRanks historical prices for {Symbol}", symbol);
            return new StockPriceResult
            {
                Symbol = symbol,
                ProviderName = ProviderName,
                Prices = [],
                IsSuccess = false,
                ErrorMessage = ex.Message,
            };
        }
    }

    // ──────────────────────────────────────────────────────────────────────────
    // ITipRanksSnapshotProvider
    // ──────────────────────────────────────────────────────────────────────────

    public async Task<TipRanksSnapshotData?> GetSnapshot(
        string symbol,
        CancellationToken cancellationToken)
    {
        try
        {
            Logger.LogInformation("Fetching TipRanks snapshot for {Symbol}", symbol);

            await EnforceRateLimit(cancellationToken);
            var forecastTask = FetchForecastModels(symbol, cancellationToken);

            await EnforceRateLimit(cancellationToken);
            var newsTask = FetchNewsModels(symbol, cancellationToken);

            await Task.WhenAll(forecastTask, newsTask);

            var forecast = forecastTask.Result;
            var news = newsTask.Result;

            if (forecast is null && news is null)
            {
                Logger.LogWarning("No data returned from TipRanks for {Symbol}", symbol);
                return null;
            }

            var snapshot = TipRanksSnapshotExtensions.ToSnapshotData(symbol, forecast, news);

            Logger.LogInformation(
                "TipRanks snapshot for {Symbol}: consensus={Consensus}, AI={AiScore}, sentiment={Sentiment}",
                symbol, snapshot?.AllConsensus, snapshot?.AiScore, snapshot?.SentimentLabel);

            return snapshot;
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Error fetching TipRanks snapshot for {Symbol}", symbol);
            return null;
        }
    }

    // ──────────────────────────────────────────────────────────────────────────
    // Private fetch helpers
    // ──────────────────────────────────────────────────────────────────────────

    private Task<TipRanksPayloadModelsDto?> FetchForecastModels(
        string symbol,
        CancellationToken cancellationToken)
        => FetchPayloadModels(symbol, "stock-forecast", cancellationToken);

    private Task<TipRanksPayloadModelsDto?> FetchNewsModels(
        string symbol,
        CancellationToken cancellationToken)
        => FetchPayloadModels(symbol, "stock-news", cancellationToken);

    private async Task<TipRanksPayloadModelsDto?> FetchPayloadModels(
        string symbol,
        string tab,
        CancellationToken cancellationToken)
    {
        using var client = CreateClient();
        // Symbol must be UPPERCASE; payload endpoints require no cookie.
        var url = $"stocks/{Uri.EscapeDataString(symbol).ToUpperInvariant()}/{tab}/payload.json";

        var response = await client.GetAsync(url, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            Logger.LogWarning(
                "TipRanks {Tab} payload returned {StatusCode} for {Symbol}",
                tab, response.StatusCode, symbol);
            return null;
        }

        var payload = await response.Content.ReadFromJsonAsync<TipRanksPayloadDto>(
            cancellationToken: cancellationToken);

        return payload?.Models;
    }

    private RatingResult Failure(string symbol, string message, bool isNotFound = false) => new()
    {
        Symbol = symbol,
        ProviderName = ProviderName,
        IsSuccess = false,
        IsNotFound = isNotFound,
        ErrorMessage = message
    };

    private PriceTargetResult PriceTargetFailure(string symbol, string message, bool isNotFound = false) => new()
    {
        Symbol = symbol,
        ProviderName = ProviderName,
        IsSuccess = false,
        IsNotFound = isNotFound,
        ErrorMessage = message
    };

    private SentimentResult SentimentFailure(string symbol, string message, bool isNotFound = false) => new()
    {
        Symbol = symbol,
        ProviderName = ProviderName,
        IsSuccess = false,
        IsNotFound = isNotFound,
        ErrorMessage = message
    };
}
