using System.Net.Http.Json;
using System.Text.Json;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.YahooFinance.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BullMonitor.Mine.YahooFinance.Providers;

using BullMonitor.Common.Interfaces;
using BullMonitor.Common.Utilities;
using BullMonitor.Mine.Abstractions.Interfaces;

internal sealed class YahooFinanceRatingProvider : YahooFinanceProviderBase, IRatingProvider
{
    public YahooFinanceRatingProvider(
        IHttpClientFactory httpClientFactory,
        ILogger<YahooFinanceRatingProvider> logger,
        IOptions<YahooFinanceOptions> options,
        IDateTimeProvider dateTimeProvider)
        : base(httpClientFactory, logger, options, dateTimeProvider) { }

    public async Task<RatingResult> GetRatingHistory(
        string symbol,
        DateTime? startDate,
        CancellationToken cancellationToken)
    {
        try
        {
            Logger.LogInformation("Fetching rating history for {Symbol}", symbol);

            if (TickerSymbolUtilities.IsInvalidUrlTicker(symbol))
            {
                Logger.LogWarning("Yahoo Finance API will return null for {Symbol} with invalid character.",
                    symbol);

                return new RatingResult
                {
                    Symbol = symbol,
                    ProviderName = ProviderName,
                    IsSuccess = false,
                    ErrorMessage = $"Ticker invalid"
                };
            }

            await EnforceRateLimit(cancellationToken);

            using var client = CreateClient();
            var url = $"/v10/finance/quoteSummary/{TickerSymbolUtilities.CleanUrlTicker(symbol)}?modules=upgradeDowngradeHistory";

            var response = await client.GetAsync(url, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync(cancellationToken);
                Logger.LogWarning("Yahoo Finance API returned {StatusCode} for {Symbol}: {Error}",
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
            var yahooResponse = JsonSerializer.Deserialize<YahooQuoteSummaryResponse>(content);

            if (yahooResponse?.QuoteSummary?.Result == null || yahooResponse.QuoteSummary.Result.Length == 0)
            {
                Logger.LogWarning("No rating data returned from Yahoo Finance for {Symbol}", symbol);
                return new RatingResult
                {
                    Symbol = symbol,
                    ProviderName = ProviderName,
                    IsSuccess = false,
                    ErrorMessage = "No rating data available"
                };
            }

            var result = yahooResponse.QuoteSummary.Result[0];
            var events = result.ToRatingEvents(symbol, startDate);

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
            var url = $"/v10/finance/quoteSummary/{symbol}?modules=recommendationTrend,financialData";

            var response = await client.GetAsync(url, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                Logger.LogWarning("Yahoo Finance API returned {StatusCode} for {Symbol}",
                    response.StatusCode, symbol);
                return null;
            }

            var yahooResponse = await response.Content.ReadFromJsonAsync<YahooQuoteSummaryResponse>(cancellationToken);

            if (yahooResponse?.QuoteSummary?.Result == null || yahooResponse.QuoteSummary.Result.Length == 0)
            {
                Logger.LogWarning("No consensus data returned from Yahoo Finance for {Symbol}", symbol);
                return null;
            }

            var result = yahooResponse.QuoteSummary.Result[0];
            var consensus = result.ToRatingConsensus(symbol);

            if (consensus != null)
            {
                Logger.LogInformation("Successfully fetched consensus for {Symbol}: {Buy} buy, {Hold} hold, {Sell} sell",
                    symbol, consensus.BuyCount, consensus.HoldCount, consensus.SellCount);
            }

            return consensus;
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Error fetching current consensus for {Symbol}", symbol);
            return null;
        }
    }
}
