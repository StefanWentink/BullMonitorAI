using System.Net.Http.Json;
using System.Text.Json;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Interfaces;
using BullMonitor.Mine.FinancialModelingPrep.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BullMonitor.Mine.FinancialModelingPrep.Providers;

internal sealed class FmpStockPriceProvider : FmpProviderBase, IStockPriceProvider
{
    public FmpStockPriceProvider(
        IHttpClientFactory httpClientFactory,
        ILogger<FmpStockPriceProvider> logger,
        IOptions<FinancialModelingPrepOptions> options)
        : base(httpClientFactory, logger, options) { }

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
            var fromDate = startDate.ToString("yyyy-MM-dd");
            var toDate = endDate.ToString("yyyy-MM-dd");

            var url = $"/v3/historical-price-full/{symbol}?from={fromDate}&to={toDate}&apikey={Options.ApiKey}";

            var response = await client.GetAsync(url, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync(cancellationToken);
                Logger.LogWarning("FMP API returned {StatusCode} for {Symbol}: {Error}",
                    response.StatusCode, symbol, errorContent);

                return new StockPriceResult
                {
                    Symbol = symbol,
                    ProviderName = ProviderName,
                    IsSuccess = false,
                    ErrorMessage = $"HTTP {response.StatusCode}: {errorContent}"
                };
            }

            var content = await response.Content.ReadAsStringAsync(cancellationToken);
            var fmpResponse = JsonSerializer.Deserialize<FmpHistoricalPriceResponse>(content);

            if (fmpResponse == null || fmpResponse.Historical == null || fmpResponse.Historical.Length == 0)
            {
                Logger.LogWarning("No data returned from FMP for {Symbol}", symbol);
                return new StockPriceResult
                {
                    Symbol = symbol,
                    ProviderName = ProviderName,
                    IsSuccess = false,
                    ErrorMessage = "No data available"
                };
            }

            var prices = fmpResponse.ToStockPrices(symbol);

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

            await EnforceRateLimit(cancellationToken);

            using var client = CreateClient();
            var url = $"/v3/quote/{symbol}?apikey={Options.ApiKey}";

            var response = await client.GetAsync(url, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                Logger.LogWarning("FMP API returned {StatusCode} for {Symbol}",
                    response.StatusCode, symbol);
                return null;
            }

            var quotes = await response.Content.ReadFromJsonAsync<FmpQuote[]>(cancellationToken);

            if (quotes == null || quotes.Length == 0)
            {
                Logger.LogWarning("No quote data returned from FMP for {Symbol}", symbol);
                return null;
            }

            var priceData = quotes[0].ToLatestPrice();

            if (priceData != null)
            {
                Logger.LogInformation("Successfully fetched latest price for {Symbol}: ${Price}",
                    symbol, priceData.Close);
            }

            return priceData;
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Error fetching latest price for {Symbol}", symbol);
            return null;
        }
    }
}
