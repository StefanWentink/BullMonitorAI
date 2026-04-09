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

/// <summary>
/// Fetches OHLCV price history from TipRanks' <c>stock-historical-prices/payload.json</c>
/// endpoint (no cookie / Cloudflare protection required) and exposes it as
/// <see cref="TipRanksPriceData"/> for use by <c>StockPriceImportService</c>.
/// </summary>
internal sealed class TipRanksPriceProvider
    : TipRanksProviderBase
    , IExternalDataProvider<ProviderResult<TipRanksPriceData>>
{
    public TipRanksPriceProvider(
        IHttpClientFactory httpClientFactory,
        ILogger<TipRanksPriceProvider> logger,
        IOptions<TipRanksOptions> options)
        : base(httpClientFactory, options, logger) { }

    public async Task<ProviderResult<TipRanksPriceData>?> GetSnapshot(
        string symbol,
        CancellationToken cancellationToken)
    {
        try
        {
            Logger.LogInformation("Fetching TipRanks price history for {Symbol}", symbol);

            if (TickerSymbolUtilities.IsInvalidUrlTicker(symbol))
            {
                Logger.LogWarning("TipRanks will return null for {Symbol} with invalid character.", symbol);
                return ProviderResultFactory.CreateFailure<ProviderResult<TipRanksPriceData>>(
                    symbol, ProviderName, $"Ticker '{symbol}' contains invalid characters.", isNotFound: true);
            }

            await EnforceRateLimit(cancellationToken);

            using var client = CreateClient();
            // Symbol must be UPPERCASE; stock-historical-prices requires no cookie.
            var url = $"stocks/{TickerSymbolUtilities.CleanUrlTicker(symbol)}/stock-historical-prices/payload.json";

            var response = await client.GetAsync(url, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                Logger.LogWarning(
                    "TipRanks stock-historical-prices returned {StatusCode} for {Symbol}",
                    response.StatusCode, symbol);

                var isNotFound = response.StatusCode == System.Net.HttpStatusCode.NotFound
                    || response.StatusCode == System.Net.HttpStatusCode.BadRequest;

                return ProviderResultFactory.CreateFailure<ProviderResult<TipRanksPriceData>>(
                    symbol,
                    ProviderName,
                    $"HTTP {(int)response.StatusCode} from stock-historical-prices for {symbol}",
                    isNotFound: isNotFound);
            }

            TipRanksPayloadDto? payload;
            try
            {
                payload = await response.Content.ReadFromJsonAsync<TipRanksPayloadDto>(
                    cancellationToken: cancellationToken);
            }
            catch (System.Text.Json.JsonException ex)
            {
                Logger.LogError(ex, "Failed to parse TipRanks price history for {Symbol}", symbol);
                return ProviderResultFactory.CreateFailure<ProviderResult<TipRanksPriceData>>(
                    symbol, ProviderName, ex.Message);
            }

            var stock = payload?
                .Models?
                .Stocks?
                .FirstOrDefault(s => string.Equals(s.Ticker, symbol, StringComparison.OrdinalIgnoreCase));

            var stockExtra = payload?
                .Models?
                .StocksExtra?
                .FirstOrDefault(s => string.Equals(s.Ticker, symbol, StringComparison.OrdinalIgnoreCase));

            if (stock is null || stockExtra is null)
            {
                Logger.LogWarning("TipRanks price history payload contained no stock entry for {Symbol}", symbol);
                return ProviderResultFactory.CreateFailure<ProviderResult<TipRanksPriceData>>(
                    symbol, ProviderName, $"No stock entry for {symbol} in price history payload", isNotFound: true);
            }

            var priceHistory = stockExtra.ToPriceHistory(symbol);

            // Fall back to the current-session quote when history is absent or as the "latest" price.
            var latestPrice = priceHistory.Count > 0
                ? priceHistory.MaxBy(p => p.Date)
                : stock.ToLatestPrice(symbol);

            Logger.LogInformation(
                "TipRanks price history for {Symbol}: {Count} bars, latest={Date:yyyy-MM-dd}, close={Close}",
                symbol, priceHistory.Count, latestPrice?.Date, latestPrice?.Close);

            return new ProviderResult<TipRanksPriceData>
            {
                Symbol = symbol,
                ProviderName = ProviderName,
                IsSuccess = true,
                Result = new TipRanksPriceData
                {
                    LatestPrice = latestPrice,
                    PriceHistory = priceHistory,
                }
            };
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Error fetching TipRanks price history for {Symbol}", symbol);
            return ProviderResultFactory.CreateFailure<ProviderResult<TipRanksPriceData>>(
                symbol, ProviderName, ex.Message);
        }
    }
}
