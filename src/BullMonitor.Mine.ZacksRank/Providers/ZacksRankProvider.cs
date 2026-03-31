using System.Net.Http.Json;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.ZacksRank.Dtos;
using BullMonitor.Mine.ZacksRank.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BullMonitor.Mine.ZacksRank.Providers;

internal sealed class ZacksRankProvider
    : ZacksProviderBase
    , IRatingProvider
    , IStockPriceProvider
    , IEarningsEstimateProvider
    , IExternalDataProvider<ZacksSnapshotData>
{
    public ZacksRankProvider(
        IHttpClientFactory httpClientFactory,
        ILogger<ZacksRankProvider> logger,
        IOptions<ZacksRankOptions> options)
        : base(httpClientFactory, logger, options) { }

    // ── IRatingProvider ───────────────────────────────────────────────────────

    public async Task<RatingResult> GetRatingHistory(
        string symbol,
        DateTime? startDate,
        CancellationToken cancellationToken)
    {
        try
        {
            Logger.LogInformation("Fetching Zacks rank for {Symbol}", symbol);
            await EnforceRateLimit(cancellationToken);

            var quote = await FetchQuote(symbol, cancellationToken);
            if (quote is null)
                return RatingFailure(symbol, "No data returned from Zacks quote feed", isNotFound: true);

            // Only current state is available — no historical rank-change events.
            var events = new List<RatingEvent> { quote.ToRatingEvent(symbol) };

            Logger.LogInformation("Zacks rank for {Symbol}: {Rank} ({Text})",
                symbol, quote.ZacksRank, quote.ZacksRankText);

            return new RatingResult
            {
                Symbol = symbol,
                ProviderName = ProviderName,
                Events = events,
                IsSuccess = true
            };
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Error fetching Zacks rating history for {Symbol}", symbol);
            return RatingFailure(symbol, ex.Message);
        }
    }

    public async Task<RatingConsensus?> GetCurrentConsensus(
        string symbol,
        CancellationToken cancellationToken)
    {
        try
        {
            Logger.LogInformation("Fetching Zacks consensus for {Symbol}", symbol);
            await EnforceRateLimit(cancellationToken);

            var quote = await FetchQuote(symbol, cancellationToken);
            var consensus = quote?.ToRatingConsensus(symbol);

            if (consensus is null)
            {
                Logger.LogWarning("No Zacks rank data returned for {Symbol}", symbol);
                return null;
            }

            Logger.LogInformation(
                "Zacks rank for {Symbol}: {Rating} (rank={Rank})",
                symbol, consensus.ConsensusRating, quote!.ZacksRank);

            return consensus;
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Error fetching Zacks consensus for {Symbol}", symbol);
            return null;
        }
    }

    // ── IStockPriceProvider ───────────────────────────────────────────────────

    public async Task<StockPriceData?> GetLatestPrice(
        string symbol,
        CancellationToken cancellationToken)
    {
        try
        {
            Logger.LogInformation("Fetching Zacks latest price for {Symbol}", symbol);
            await EnforceRateLimit(cancellationToken);

            var quote = await FetchQuote(symbol, cancellationToken);
            var price = quote?.ToLatestPrice(symbol);

            if (price is null)
                Logger.LogWarning("No price data returned from Zacks for {Symbol}", symbol);
            else
                Logger.LogInformation("Zacks price for {Symbol}: {Price}", symbol, price.Close);

            return price;
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Error fetching Zacks latest price for {Symbol}", symbol);
            return null;
        }
    }

    public async Task<StockPriceResult> GetHistoricalPrices(
        string symbol,
        DateTime startDate,
        DateTime endDate,
        CancellationToken cancellationToken)
    {
        try
        {
            Logger.LogInformation(
                "Fetching Zacks historical prices for {Symbol} from {Start:yyyy-MM-dd} to {End:yyyy-MM-dd}",
                symbol, startDate, endDate);
            await EnforceRateLimit(cancellationToken);

            var chart = await FetchChartData(symbol, cancellationToken);
            if (chart is null)
                return PriceFailure(symbol, "No chart data returned from Zacks", isNotFound: true);

            var prices = chart.ToPriceHistory(symbol, startDate, endDate);

            Logger.LogInformation("Retrieved {Count} daily price points for {Symbol}", prices.Count, symbol);

            return new StockPriceResult
            {
                Symbol = symbol,
                ProviderName = ProviderName,
                Prices = prices,
                IsSuccess = true
            };
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Error fetching Zacks historical prices for {Symbol}", symbol);
            return PriceFailure(symbol, ex.Message);
        }
    }

    // ── IEarningsEstimateProvider ─────────────────────────────────────────────

    public async Task<EarningsEstimateResult> GetEarningsEstimates(
        string symbol,
        CancellationToken cancellationToken)
    {
        try
        {
            Logger.LogInformation("Fetching Zacks earnings estimates for {Symbol}", symbol);

            await EnforceRateLimit(cancellationToken);
            var quoteTask = FetchQuote(symbol, cancellationToken);

            await EnforceRateLimit(cancellationToken);
            var chartTask = FetchChartData(symbol, cancellationToken);

            await Task.WhenAll(quoteTask, chartTask);

            var quote = quoteTask.Result;
            var chart = chartTask.Result;

            if (quote is null && chart is null)
                return EarningsFailure(symbol, "No data returned from Zacks");

            var result = quote.ToEarningsEstimateResult(chart, symbol, ProviderName);

            Logger.LogInformation(
                "Zacks earnings for {Symbol}: {Years} forward years, {Surprises} surprise points, next earnings={NextEarnings:yyyy-MM-dd}",
                symbol, result.ForwardEstimates.Count, result.SurpriseHistory.Count, result.NextEarningsDate);

            return result;
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Error fetching Zacks earnings estimates for {Symbol}", symbol);
            return EarningsFailure(symbol, ex.Message);
        }
    }

    // ── Fetch helpers ─────────────────────────────────────────────────────────

    private async Task<ZacksQuoteEntryDto?> FetchQuote(string symbol, CancellationToken cancellationToken)
    {
        using var client = CreateQuoteFeedClient();
        var url = $"index.php?t={Uri.EscapeDataString(symbol.ToUpperInvariant())}";

        var response = await client.GetAsync(url, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            Logger.LogWarning("Zacks quote feed returned {StatusCode} for {Symbol}", response.StatusCode, symbol);
            return null;
        }

        var feed = await response.Content.ReadFromJsonAsync<Dictionary<string, ZacksQuoteEntryDto>>(
            cancellationToken: cancellationToken);

        return feed?.GetValueOrDefault(symbol.ToUpperInvariant());
    }

    private async Task<ZacksChartDataDto?> FetchChartData(string symbol, CancellationToken cancellationToken)
    {
        using var client = CreateChartDataClient();
        var url = BuildChartDataPath(symbol.ToUpperInvariant());

        var response = await client.GetAsync(url, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            Logger.LogWarning("Zacks chart data returned {StatusCode} for {Symbol}", response.StatusCode, symbol);
            return null;
        }

        return await response.Content.ReadFromJsonAsync<ZacksChartDataDto>(
            cancellationToken: cancellationToken);
    }

    // ── IZacksSnapshotProvider ────────────────────────────────────────────────

    public async Task<ZacksSnapshotData?> GetSnapshot(
        string symbol,
        CancellationToken cancellationToken)
    {
        try
        {
            Logger.LogInformation("Fetching Zacks snapshot for {Symbol}", symbol);
            await EnforceRateLimit(cancellationToken);

            var quote = await FetchQuote(symbol, cancellationToken);
            if (quote is null)
            {
                Logger.LogWarning("No data returned from Zacks quote feed for {Symbol}", symbol);
                return null;
            }

            return quote.ToSnapshotData(symbol);
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Error fetching Zacks snapshot for {Symbol}", symbol);
            return null;
        }
    }

    // ── Result factories ──────────────────────────────────────────────────────

    private RatingResult RatingFailure(string symbol, string message, bool isNotFound = false) => new()
    {
        Symbol = symbol,
        ProviderName = ProviderName,
        IsSuccess = false,
        IsNotFound = isNotFound,
        ErrorMessage = message
    };

    private StockPriceResult PriceFailure(string symbol, string message, bool isNotFound = false) => new()
    {
        Symbol = symbol,
        ProviderName = ProviderName,
        IsSuccess = false,
        IsNotFound = isNotFound,
        ErrorMessage = message
    };

    private EarningsEstimateResult EarningsFailure(string symbol, string message, bool isNotFound = false) => new()
    {
        Symbol = symbol,
        ProviderName = ProviderName,
        IsSuccess = false,
        IsNotFound = isNotFound,
        ErrorMessage = message
    };
}
