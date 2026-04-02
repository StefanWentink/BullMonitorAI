using System.Net.Http.Json;
using System.Text.Json;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Mine.FinancialModelingPrep.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BullMonitor.Mine.FinancialModelingPrep.Providers;

internal sealed class FmpRatingProvider
: FmpProviderBase
, IRatingProvider
{
    public FmpRatingProvider(
        IHttpClientFactory httpClientFactory,
        ILogger<FmpRatingProvider> logger,
        IOptions<FinancialModelingPrepOptions> options)
        : base(httpClientFactory, logger, options) { }

    public async Task<RatingResult> GetRatingHistory(
        string symbol,
        DateTime? startDate,
        CancellationToken cancellationToken)
    {
        try
        {
            Logger.LogInformation("Fetching rating history for {Symbol}", symbol);

            await EnforceRateLimit(cancellationToken);

            using var client = CreateClient();
            var url = $"/v4/upgrades-downgrades?symbol={symbol}&limit=1000&apikey={Options.ApiKey}";

            var response = await client.GetAsync(url, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync(cancellationToken);
                Logger.LogWarning("FMP API returned {StatusCode} for {Symbol}: {Error}",
                    response.StatusCode, symbol, errorContent);

                return new RatingResult
                {
                    Symbol = symbol,
                    ProviderName = ProviderName,
                    IsSuccess = false,
                    ErrorMessage = $"HTTP {response.StatusCode}: {errorContent}"
                };
            }

            var content = await response.Content.ReadAsStringAsync(cancellationToken);
            var upgrades = JsonSerializer.Deserialize<FmpUpgradeDowngrade[]>(content);

            if (upgrades == null || upgrades.Length == 0)
            {
                Logger.LogWarning("No rating data returned from FMP for {Symbol}", symbol);
                return new RatingResult
                {
                    Symbol = symbol,
                    ProviderName = ProviderName,
                    IsSuccess = false,
                    ErrorMessage = "No rating data available"
                };
            }

            var events = upgrades.ToRatingEvents(symbol, startDate);

            Logger.LogInformation("Successfully fetched {Count} rating events for {Symbol}", events.Count, symbol);

            return new RatingResult
            {
                Symbol = symbol,
                ProviderName = ProviderName,
                Events = events,
                RawDataJson = content,
                IsSuccess = true
            };
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Error fetching rating history for {Symbol}", symbol);
            return new RatingResult
            {
                Symbol = symbol,
                ProviderName = ProviderName,
                IsSuccess = false,
                ErrorMessage = ex.Message
            };
        }
    }

    public async Task<RatingConsensus?> GetCurrentConsensus(
        string symbol,
        CancellationToken cancellationToken)
    {
        try
        {
            Logger.LogInformation("Fetching current consensus for {Symbol}", symbol);

            await EnforceRateLimit(cancellationToken);

            using var client = CreateClient();
            var sixMonthsAgo = DateTime.UtcNow.AddMonths(-6);
            var consensus = await GetConsensusFromRecentRatings(client, symbol, sixMonthsAgo, cancellationToken);
            if (consensus != null)
            {
                Logger.LogInformation(
                    "Successfully calculated consensus from {Total} analyst ratings for {Symbol}: {Rating} (Buy: {Buy}, Hold: {Hold}, Sell: {Sell})",
                    consensus.BuyCount + consensus.HoldCount + consensus.SellCount,
                    symbol,
                    consensus.ConsensusRating,
                    consensus.BuyCount,
                    consensus.HoldCount,
                    consensus.SellCount);
                return consensus;
            }

            consensus = await GetPriceTargetConsensus(client, symbol, cancellationToken);
            if (consensus != null)
            {
                Logger.LogInformation("Successfully fetched FMP pre-calculated consensus for {Symbol}: {Rating}",
                    symbol, consensus.ConsensusRating);
                return consensus;
            }

            Logger.LogWarning("No consensus data available for {Symbol}", symbol);
            return null;
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Error fetching current consensus for {Symbol}", symbol);
            return null;
        }
    }

    private async Task<RatingConsensus?> GetConsensusFromRecentRatings(
        HttpClient client,
        string symbol,
        DateTime startDate,
        CancellationToken cancellationToken)
    {
        try
        {
            var url = $"/v4/upgrades-downgrades?symbol={symbol}&limit=1000&apikey={Options.ApiKey}";

            var response = await client.GetAsync(url, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            var allUpgrades = await response.Content.ReadFromJsonAsync<FmpUpgradeDowngrade[]>(cancellationToken);

            if (allUpgrades == null || allUpgrades.Length == 0)
            {
                return null;
            }

            var recentUpgrades = allUpgrades
                .Where(u => u.PublishedDate.HasValue && u.PublishedDate.Value >= startDate)
                .ToArray();

            if (recentUpgrades.Length == 0)
            {
                return null;
            }

            return recentUpgrades.ToRatingConsensusFromEvents(symbol, considerMostRecentOnly: true);
        }
        catch
        {
            return null;
        }
    }

    private async Task<RatingConsensus?> GetPriceTargetConsensus(
        HttpClient client,
        string symbol,
        CancellationToken cancellationToken)
    {
        try
        {
            var url = $"/v4/price-target-consensus?symbol={symbol}&apikey={Options.ApiKey}";

            var response = await client.GetAsync(url, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            var consensusArray = await response.Content.ReadFromJsonAsync<FmpPriceTargetConsensus[]>(cancellationToken);

            if (consensusArray == null || consensusArray.Length == 0)
            {
                return null;
            }

            return consensusArray[0].ToRatingConsensus(symbol);
        }
        catch
        {
            return null;
        }
    }
}
