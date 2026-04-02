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

internal sealed class YahooFinanceStockPriceProvider
    : YahooFinanceProviderBase
    , IStockPriceProvider
{
    public YahooFinanceStockPriceProvider(
        IHttpClientFactory httpClientFactory,
        ILogger<YahooFinanceStockPriceProvider> logger,
        IOptions<YahooFinanceOptions> options,
        IDateTimeProvider dateTimeProvider)
        : base(httpClientFactory, logger, options, dateTimeProvider) { }

    public async Task<StockPriceResult> GetHistoricalPrices(
        string symbol,
        DateTime startDate,
        DateTime endDate,
        CancellationToken cancellationToken)
    {
        try
        {
            Logger.LogInformation("Fetching historical prices for {Symbol} from {StartDate} to {EndDate}",
                symbol, startDate, endDate);

            await EnforceRateLimit(cancellationToken);

            using var client = CreateClient();
            var period1 = new DateTimeOffset(startDate).ToUnixTimeSeconds();
            var period2 = new DateTimeOffset(endDate).ToUnixTimeSeconds();

            if (TickerSymbolUtilities.IsInvalidUrlTicker(symbol))
            {
                // Uri.EscapeDataString(ticker)
                Logger.LogWarning("Yahoo Finance API will return null for {Symbol} with invalid character.",
                    symbol);

                return new StockPriceResult
                {
                    Symbol = symbol,
                    ProviderName = ProviderName,
                    IsSuccess = false,
                    IsNotFound = true,
                    ErrorMessage = $"Ticker invalid"
                };
            }

            var url = $"/v8/finance/chart/{TickerSymbolUtilities.CleanUrlTicker(symbol)}?period1={period1}&period2={period2}&interval=1d&events=history";

            var response = await client.GetAsync(url, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync(cancellationToken);
                Logger.LogWarning("Yahoo Finance API returned {StatusCode} for {Symbol}: {Error}",
                    response.StatusCode, symbol, errorContent);

                return new StockPriceResult
                {
                    Symbol = symbol,
                    ProviderName = ProviderName,
                    IsSuccess = false,
                    IsNotFound = response.StatusCode == System.Net.HttpStatusCode.NotFound,
                    ErrorMessage = $"HTTP {response.StatusCode}: {errorContent}"
                };
            }

            var content = await response.Content.ReadAsStringAsync(cancellationToken);
            var yahooResponse = JsonSerializer.Deserialize<YahooChartResponse>(content);

            if (yahooResponse?.Chart?.Result == null || yahooResponse.Chart.Result.Length == 0)
            {
                Logger.LogWarning("No data returned from Yahoo Finance for {Symbol}", symbol);
                return new StockPriceResult
                {
                    Symbol = symbol,
                    ProviderName = ProviderName,
                    IsSuccess = false,
                    IsNotFound = true,
                    ErrorMessage = "No data available"
                };
            }

            var result = yahooResponse.Chart.Result[0];
            var prices = result.ToStockPrices(symbol);

            Logger.LogInformation("Successfully fetched {Count} price points for {Symbol}", prices.Count, symbol);

            return new StockPriceResult
            {
                Symbol = symbol,
                ProviderName = ProviderName,
                Prices = prices,
                RawDataJson = content,
                IsSuccess = true
            };
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Error fetching historical prices for {Symbol}", symbol);
            return new StockPriceResult
            {
                Symbol = symbol,
                ProviderName = ProviderName,
                IsSuccess = false,
                ErrorMessage = ex.Message
            };
        }
    }

    public async Task<StockPriceData?> GetLatestPrice(
        string symbol,
        CancellationToken cancellationToken)
    {
        try
        {
            Logger.LogInformation("Fetching latest price for {Symbol}", symbol);

            if (TickerSymbolUtilities.IsInvalidUrlTicker(symbol))
            {
                // Uri.EscapeDataString(ticker)
                Logger.LogWarning("Yahoo Finance API will return null for {Symbol} with invalid character.",
                    symbol);
                return null;
            }

            await EnforceRateLimit(cancellationToken);

            using var client = CreateClient();
            var url = $"/v8/finance/chart/{TickerSymbolUtilities.CleanUrlTicker(symbol)}?interval=1d&range=1d";

            var response = await client.GetAsync(url, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                Logger.LogWarning("Yahoo Finance API returned {StatusCode} for {Symbol}",
                    response.StatusCode, symbol);
                return null;
            }

            var yahooResponse = await response.Content.ReadFromJsonAsync<YahooChartResponse>(cancellationToken);

            if (yahooResponse?.Chart?.Result == null || yahooResponse.Chart.Result.Length == 0)
            {
                Logger.LogWarning("No data returned from Yahoo Finance for {Symbol}", symbol);
                return null;
            }

            var result = yahooResponse.Chart.Result[0];
            var meta = result.Meta;

            if (meta?.RegularMarketPrice == null)
            {
                Logger.LogWarning("No price data available for {Symbol}", symbol);
                return null;
            }

            var priceData = new StockPriceData
            {
                Symbol = symbol,
                Date = DateTime.UtcNow.Date,
                Open = meta.RegularMarketPrice ?? 0,
                High = meta.RegularMarketPrice ?? 0,
                Low = meta.RegularMarketPrice ?? 0,
                Close = meta.RegularMarketPrice ?? 0,
                AdjustedClose = meta.RegularMarketPrice ?? 0,
                Volume = result.Meta?.RegularMarketVolume ?? 0
            };

            Logger.LogInformation("Successfully fetched latest price for {Symbol}: ${Price}",
                symbol, priceData.Close);

            return priceData;
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Error fetching latest price for {Symbol}", symbol);
            return null;
        }
    }
}
