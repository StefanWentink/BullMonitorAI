using BullMonitor.Common.Utilities;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Factories;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions.Requests;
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

    public Task<ProviderResult<TipRanksData>?> GetSnapshot(
        ExternalApiRequest request,
        CancellationToken cancellationToken)
        => GetSnapshot(request.Symbol, cancellationToken);

    public async Task<ProviderResult<TipRanksData>?> GetSnapshot(
        string symbol,
        CancellationToken cancellationToken)
    {
        try
        {
            Logger.LogInformation("Fetching TipRanks snapshot for {Symbol}", symbol);

            if (IsInvalidSymbol(symbol))
            {
                Logger.LogWarning("TipRanks API will return null for {Symbol} with invalid character.", symbol);
                return ProviderResultFactory.CreateFailure<ProviderResult<TipRanksData>>(
                    symbol, ProviderName, $"TipRanks API will return null for {symbol} with invalid character.");
            }

            // Each FetchPayloadModels call goes through EnforceRateLimit so every HTTP
            // request is tracked in the sliding-window.  Tasks are started concurrently
            // (7 tab fetches + 1 primary) — per-stock wall-time is dominated by the
            // slowest tab rather than their sum.  A linked CancellationTokenSource
            // ensures the 7 subtasks are signalled for cancellation if the primary
            // fetch fails, so they stop at their next await rather than completing
            // into a result that will be discarded.
            using var cancellationTokenSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var linkedToken = cancellationTokenSource.Token;

            var rawTask = FetchData(symbol, linkedToken);
            var fetchInsiderTransactionsTask = FetchInsiderTransactions(symbol, linkedToken);
            var fetchStatisticsTask = FetchStatistics(symbol, linkedToken);
            var fetchTechnicalAnalysisTask = FetchTechnicalAnalysis(symbol, linkedToken);
            var fetchEarningsCalendarTask = FetchEarningsCalendar(symbol, linkedToken);
            var fetchHedgeFundsTask = FetchHedgeFunds(symbol, linkedToken);
            var fetchDividendsTask = FetchDividends(symbol, linkedToken);
            var fetchOptionsActivityTask = FetchOptionsActivity(symbol, linkedToken);
            var fetchDrugPipelineTask = FetchDrugPipeline(symbol, linkedToken);
            var fetchBuybacksTask = FetchBuybacks(symbol, linkedToken);
            var fetchBloggerPostsTask = FetchBloggerPosts(symbol, linkedToken);
            var fetchMediaCoverageTask = FetchMediaCoverage(symbol, linkedToken);
            var fetchQuarterlyRatiosTask = FetchQuarterlyRatios(symbol, linkedToken);

            var raw = await rawTask;

            if (!raw.IsSuccess)
            {
                await cancellationTokenSource.CancelAsync();
                return ProviderResultFactory.CreateFailure<ProviderResult<TipRanksData>>(raw);
            }

            var models = raw.Result!.Models;
            var stock = models?.Stocks?.FirstOrDefault(s => string.Equals(s.Ticker, symbol, StringComparison.OrdinalIgnoreCase));
            if (stock is null)
            {
                await cancellationTokenSource.CancelAsync();
                Logger.LogWarning("TipRanks snapshot payload contained no stock entry for {Symbol}", symbol);
                return ProviderResultFactory.CreateFailure<ProviderResult<TipRanksData>>(
                    symbol, ProviderName, $"No stock entry for {symbol} in snapshot payload; symbol availability is unknown");
            }

            var snapshot = TipRanksSnapshotExtensions.ToSnapshotData(symbol, models);

            if (snapshot is null)
            {
                await cancellationTokenSource.CancelAsync();
                return ProviderResultFactory.CreateFailure<ProviderResult<TipRanksData>>(symbol, ProviderName, "Failed to map TipRanks snapshot data");
            }

            var latestPrice = stock.ToLatestPrice(symbol);
            var priceHistory = stock?.ToPriceHistory(symbol) ?? [];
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

            var stockExtra = models?.StocksExtra?.FirstOrDefault(e => string.Equals(e.Ticker, symbol, StringComparison.OrdinalIgnoreCase));
            var kpis = stockExtra?.Kpis.ToKpiDataPoints() ?? [];

            var (insiderActivity, insiderRecords, insiderMonthlySummaries) = await fetchInsiderTransactionsTask;
            var (shortInterest, statsFundamentals) = await fetchStatisticsTask;
            var extendedTechnical = await fetchTechnicalAnalysisTask;
            var earningsCalendar = await fetchEarningsCalendarTask;
            var hedgeFundActivity = await fetchHedgeFundsTask;
            var dividends = await fetchDividendsTask;
            var optionsActivity = await fetchOptionsActivityTask;
            var drugPipeline = await fetchDrugPipelineTask;
            var buybacks = await fetchBuybacksTask;
            var bloggerPosts = await fetchBloggerPostsTask;
            var mediaCoverage = await fetchMediaCoverageTask;
            var quarterlyRatios = await fetchQuarterlyRatiosTask;

            // Supplement aianalyst fundamentals with fields only available from stock-statistics
            // (Beta, EpsGrowth, EpsTtm, PayoutRatio, PriceFreeCashFlowRatio, EnterpriseValue, YieldForward).
            fundamentals = fundamentals.Merge(statsFundamentals);

            // Overlay RSI / MACD from the dedicated endpoint onto the base snapshot
            technical = technical.MergeExtended(extendedTechnical);

            Logger.LogInformation(
                "TipRanks snapshot for {Symbol}: smartScore={SmartScore}, consensus={Consensus}, AI={AiScore}, sentiment={Sentiment}, {RatingCount} ratings, {PtCount} price targets | data: fundamentals={HasFundamentals} insider={InsiderBuys}b/{InsiderSells}s shortInterest={HasShortInterest} rsi14={Rsi14} drugPipeline={DrugPipelineCount}",
                symbol, snapshot.SmartScore, snapshot.AllConsensus, snapshot.AiScore, snapshot.SentimentLabel,
                ratingEvents.Count, priceTargetHistory.Count,
                fundamentals is not null,
                insiderActivity?.BuyCount ?? 0, insiderActivity?.SellCount ?? 0,
                shortInterest is not null,
                technical?.Rsi14,
                drugPipeline.Count);

            return new ProviderResult<TipRanksData>
            {
                Symbol = symbol,
                ProviderName = ProviderName,
                Result = new TipRanksData
                {
                    Snapshot = snapshot,
                    LatestPrice = latestPrice,
                    PriceHistory = priceHistory,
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
                    InsiderMonthlySummaries = insiderMonthlySummaries,
                    ShortInterest = shortInterest,
                    EarningsCalendar = earningsCalendar,
                    HedgeFundActivity = hedgeFundActivity,
                    Dividends = dividends,
                    OptionsActivity = optionsActivity is not null ? [optionsActivity] : [],
                    DrugPipeline = drugPipeline,
                    Kpis = kpis,
                    Buybacks = buybacks,
                    BloggerPosts = bloggerPosts,
                    MediaCoverage = mediaCoverage,
                    QuarterlyRatios = quarterlyRatios,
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
    /// All entries in models.ratings[] on this tab are insider transactions;
    /// we select those that have a holding object (which carries description="buy"/"sell"
    /// and share count) to exclude any stray analyst-style entries with no holding data.
    /// Expert info (name/role) resolved from models.experts[] via expert.uid.
    /// </summary>
    private async Task<(InsiderActivityData? Activity, List<InsiderTransactionRecord> Records, List<InsiderMonthlySummary> MonthlySummaries)> FetchInsiderTransactions(
        string symbol,
        CancellationToken cancellationToken)
    {
        var result = await FetchPayloadModels(symbol, "stock-insider-trading", cancellationToken);
        if (!result.IsSuccess) return (null, [], []);

        var ratings = result.Result?.Ratings?
            .Where(r => r.Holding is not null)
            .ToList();

        var experts = result.Result?.Experts?
            .Where(e => e.Uid is not null)
            .ToDictionary(e => e.Uid!, e => e)
            ?? [];

        var monthlySummaries = result.Result?.StocksExtra?
            .FirstOrDefault(e => string.Equals(e.Ticker, symbol, StringComparison.OrdinalIgnoreCase))
            ?.Insiders?.Transactions
            .ToInsiderMonthlySummaries() ?? [];

        return (
            ratings.ToInsiderActivityData(symbol, experts),
            ratings.ToInsiderTransactionRecords(symbol, experts),
            monthlySummaries
        );
    }

    /// <summary>
    /// Fetches financial ratios, margin data, short-selling statistics, and supplementary
    /// fundamentals (Beta, EpsGrowth, EpsTtm, etc.) from the stock-statistics tab.
    /// Data paths:
    ///   • Ratios       → models.stocks[n].financial.ttm.ratios
    ///   • Short SI     → models.stocks[n].shortSelling  (field names TBC — run probe test to verify)
    ///   • Fundamentals → models.stocks[n].fundamentals  (Beta, EpsGrowth, EnterpriseValue, etc.)
    /// Returns (null, null) when the tab is unavailable for this symbol.
    /// </summary>
    private async Task<(ShortInterestData?, FundamentalsData?)> FetchStatistics(
        string symbol,
        CancellationToken cancellationToken)
    {
        var result = await FetchPayloadModels(symbol, "stock-statistics", cancellationToken);
        if (!result.IsSuccess) return (null, null);

        var stock = result.Result?.Stocks?
            .FirstOrDefault(s => string.Equals(s.Ticker, symbol, StringComparison.OrdinalIgnoreCase));

        var ratios = stock?.Financial?.Ttm?.Ratios;
        var fundamentals = stock?.Fundamentals?.ToFundamentalsData(symbol);

        ShortInterestData? shortInterest = ratios is null ? null : new ShortInterestData
        {
            Symbol = symbol,
            GrossMargin = ratios.GrossMargin,
            OperatingMargin = ratios.OperatingMargin,
            NetMargin = ratios.NetMargin,
            DebtToEquity = ratios.DebtToEquity,
            CurrentRatio = ratios.CurrentRatio,
            ReturnOnAssets = ratios.ReturnOnAssets,
        };

        return (shortInterest, fundamentals);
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

    /// <summary>
    /// Fetches drug pipeline entries from stock-drug-pipeline.
    /// Data is at models.stocks_extra[n].drugPipeline.{list[], count}.
    /// Returns empty list (non-fatal) for non-pharma companies.
    /// </summary>
    private async Task<List<DrugPipelineData>> FetchDrugPipeline(
        string symbol,
        CancellationToken cancellationToken)
    {
        var result = await FetchPayloadModels(symbol, "stock-drug-pipeline", cancellationToken);
        if (!result.IsSuccess) return [];

        var container = result.Result?.StocksExtra?
            .FirstOrDefault(s => string.Equals(s.Ticker, symbol, StringComparison.OrdinalIgnoreCase))
            ?.DrugPipeline;

        return container.ToDrugPipeline(symbol);
    }

    /// <summary>
    /// Fetches quarterly buyback amounts from the stock-buybacks tab.
    /// Data is at models.stocks_extra[n].buyback[].
    /// </summary>
    private async Task<List<BuybackData>> FetchBuybacks(
        string symbol,
        CancellationToken cancellationToken)
    {
        var result = await FetchPayloadModels(symbol, "stock-buybacks", cancellationToken);
        if (!result.IsSuccess) return [];

        return result.Result?.StocksExtra?
            .FirstOrDefault(s => string.Equals(s.Ticker, symbol, StringComparison.OrdinalIgnoreCase))
            ?.Buyback
            .ToBuybackData() ?? [];
    }

    /// <summary>
    /// Fetches individual blogger posts from the stock-bloggers tab.
    /// Data is at models.ratings[] with expert info at models.experts[].
    /// </summary>
    private async Task<List<BloggerPostRecord>> FetchBloggerPosts(
        string symbol,
        CancellationToken cancellationToken)
    {
        var result = await FetchPayloadModels(symbol, "stock-bloggers", cancellationToken);
        if (!result.IsSuccess) return [];

        var ratings = result.Result?.Ratings?.ToList();

        var experts = result.Result?.Experts?
            .Where(e => e.Uid is not null)
            .ToDictionary(e => e.Uid!, e => e)
            ?? [];

        return ratings.ToBloggerPostRecords(symbol, experts);
    }

    /// <summary>
    /// Fetches weekly media coverage sentiment from the stock-news tab.
    /// Data is at models.stocks_extra[n].news.mediaCoverage[].
    /// </summary>
    private async Task<List<MediaCoverageData>> FetchMediaCoverage(
        string symbol,
        CancellationToken cancellationToken)
    {
        var result = await FetchPayloadModels(symbol, "stock-news", cancellationToken);
        if (!result.IsSuccess) return [];

        return result.Result?.StocksExtra?
            .FirstOrDefault(s => string.Equals(s.Ticker, symbol, StringComparison.OrdinalIgnoreCase))
            ?.News?.MediaCoverage
            .ToMediaCoverageData() ?? [];
    }

    /// <summary>
    /// Fetches quarterly financial ratios from the stock-financials tab.
    /// Data is at models.stocks_financials[n].quarter[].ratios.
    /// </summary>
    private async Task<List<QuarterlyRatioData>> FetchQuarterlyRatios(
        string symbol,
        CancellationToken cancellationToken)
    {
        var result = await FetchPayloadModels(symbol, "stock-financials", cancellationToken);
        if (!result.IsSuccess) return [];

        return result.Result?.StocksFinancials?
            .FirstOrDefault(s => string.Equals(s.Id, symbol, StringComparison.OrdinalIgnoreCase))
            .ToQuarterlyRatios() ?? [];
    }

    private async Task<ProviderResult<TipRanksPayloadModelsDto>> FetchPayloadModels(
        string symbol,
        string tab,
        CancellationToken cancellationToken)
    {
        await EnforceRateLimit(cancellationToken);
        Logger.LogDebug("TipRanks [{Tab}] requesting {Symbol}", tab, symbol);
        using var client = CreateClient();
        var url = $"stocks/{TickerSymbolUtilities.CleanUrlTicker(symbol)}/{tab}/payload.json";

        var raw = await FetchTipRanksJsonAsync<TipRanksPayloadDto>(client, url, symbol, cancellationToken);
        if (!raw.IsSuccess)
            return ProviderResultFactory.CreateFailure<ProviderResult<TipRanksPayloadModelsDto>>(raw);

        return new ProviderResult<TipRanksPayloadModelsDto>
        {
            Symbol = symbol,
            ProviderName = ProviderName,
            Result = raw.Result?.Models
        };
    }
}
