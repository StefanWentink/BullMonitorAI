using System.Net.Http.Json;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Factories;
using BullMonitor.Mine.Abstractions.Fmp;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Mine.Abstractions.Requests;
using BullMonitor.Mine.FinancialModelingPrep.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BullMonitor.Mine.FinancialModelingPrep.Providers;

internal sealed class FmpProvider
    : FmpProviderBase
    , IExternalDataProvider<ProviderResult<FmpData>>
{
    public FmpProvider(
        IHttpClientFactory httpClientFactory,
        ILogger<FmpProvider> logger,
        IOptions<FinancialModelingPrepOptions> options)
        : base(httpClientFactory, logger, options) { }

    // ── IExternalDataProvider<ProviderResult<FmpData>> ────────────────────────

    public Task<ProviderResult<FmpData>?> GetSnapshot(
        ExternalApiRequest request,
        CancellationToken cancellationToken)
        => GetSnapshot(request.Symbol, cancellationToken);

    public async Task<ProviderResult<FmpData>?> GetSnapshot(
        string symbol,
        CancellationToken cancellationToken)
    {
        try
        {
            Logger.LogInformation("Fetching FMP snapshot for {Symbol}", symbol);

            await EnforceRateLimit(cancellationToken);
            var upgradesTask = FetchUpgradesDowngrades(symbol, cancellationToken);

            var quoteTask = FetchLatestQuote(symbol, cancellationToken);

            var upgradesResult = await upgradesTask;
            var quoteResult = await quoteTask;

            if (!upgradesResult.IsSuccess && !quoteResult.IsSuccess)
                return ProviderResultFactory.MergeFailure<ProviderResult<FmpData>>(upgradesResult, quoteResult);

            var upgrades = upgradesResult.Result ?? [];
            var ratingEvents = upgrades.ToRatingEvents(symbol, null);

            // Compute consensus from recent events; fall back to price-target endpoint
            var sixMonthsAgo = DateTime.UtcNow.AddMonths(-6);
            var recentUpgrades = upgrades
                .Where(u => u.PublishedDate.HasValue && u.PublishedDate.Value >= sixMonthsAgo)
                .ToArray();

            var ratingConsensus = recentUpgrades.Length > 0
                ? recentUpgrades.ToRatingConsensusFromEvents(symbol)
                : null;

            if (ratingConsensus is null && upgradesResult.IsSuccess)
            {
                await EnforceRateLimit(cancellationToken);
                ratingConsensus = await FetchPriceTargetConsensus(symbol, cancellationToken);
            }

            var latestPrice = quoteResult.Result?.ToLatestPrice();

            Logger.LogInformation(
                "FMP snapshot for {Symbol}: {EventCount} rating events, consensus={Consensus}",
                symbol, ratingEvents.Count, ratingConsensus?.ConsensusRating);

            return new ProviderResult<FmpData>
            {
                Symbol = symbol,
                ProviderName = ProviderName,
                IsSuccess = true,
                Result = new FmpData
                {
                    Snapshot = ratingConsensus,
                    RatingEvents = ratingEvents,
                    LatestPrice = latestPrice,
                    PriceHistory = [],
                }
            };
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Error fetching FMP snapshot for {Symbol}", symbol);
            return ProviderResultFactory.CreateFailure<ProviderResult<FmpData>>(symbol, ProviderName, ex.Message);
        }
    }

    // ── Private fetch helpers ─────────────────────────────────────────────────

    private async Task<ProviderResult<FmpUpgradeDowngrade[]>> FetchUpgradesDowngrades(
        string symbol,
        CancellationToken cancellationToken)
    {
        using var client = CreateClient();
        var url = $"/v4/upgrades-downgrades?symbol={symbol}&limit=1000&apikey={Options.ApiKey}";
        return await FetchJsonAsync<FmpUpgradeDowngrade[]>(client, url, symbol, cancellationToken);
    }

    private async Task<ProviderResult<FmpQuote>> FetchLatestQuote(
        string symbol,
        CancellationToken cancellationToken)
    {
        using var client = CreateClient();
        var url = $"/v3/quote/{symbol}?apikey={Options.ApiKey}";
        var raw = await FetchJsonAsync<FmpQuote[]>(client, url, symbol, cancellationToken);
        if (!raw.IsSuccess)
            return ProviderResultFactory.CreateFailure<ProviderResult<FmpQuote>>(raw);
        return new ProviderResult<FmpQuote>
        {
            Symbol = symbol,
            ProviderName = ProviderName,
            Result = raw.Result?.FirstOrDefault()
        };
    }

    private async Task<RatingConsensus?> FetchPriceTargetConsensus(
        string symbol,
        CancellationToken cancellationToken)
    {
        try
        {
            using var client = CreateClient();
            var url = $"/v4/price-target-consensus?symbol={symbol}&apikey={Options.ApiKey}";

            var response = await client.GetAsync(url, cancellationToken);
            if (!response.IsSuccessStatusCode)
                return null;

            var consensusArray = await response.Content.ReadFromJsonAsync<FmpPriceTargetConsensus[]>(
                cancellationToken: cancellationToken);

            return consensusArray?.FirstOrDefault()?.ToRatingConsensus(symbol);
        }
        catch
        {
            return null;
        }
    }
}
