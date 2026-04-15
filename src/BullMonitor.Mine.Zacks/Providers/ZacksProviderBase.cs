using BullMonitor.Common.Enums;
using BullMonitor.Common.Utilities;
using BullMonitor.Mine.Abstractions.Providers;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BullMonitor.Mine.Zacks.Providers;

internal abstract class ZacksProviderBase : ExternalDataProviderBase<ZacksOptions>
{
    internal const string QuoteFeedClientName = "ZacksQuoteFeed";
    internal const string ChartDataClientName = "ZacksChartData";

    protected ZacksProviderBase(
        IHttpClientFactory httpClientFactory,
        IOptions<ZacksOptions> options,
        ILogger<ZacksProviderBase> logger)
        : base(
            httpClientFactory,
            options,
            logger)
    { }

    public override ProviderName ProviderName => ProviderName.ZacksRank;

    protected HttpClient CreateQuoteFeedClient() => _httpClientFactory.CreateClient(QuoteFeedClientName);
    protected HttpClient CreateChartDataClient() => _httpClientFactory.CreateClient(ChartDataClientName);

    /// <summary>
    /// Builds the chart data URL for the given symbol and EPS years.
    /// </summary>
    protected static string BuildChartDataPath(string symbol, int[]? epsYears = null)
    {
        var years = epsYears is { Length: > 0 }
            ? epsYears
            : DefaultEpsYears();

        var timePeriod = string.Join(",", years);
        return $"data_handler/charts/?ticker={TickerSymbolUtilities.CleanUrlTicker(symbol)}" +
               $"&wrapper=price_and_eps_estimates_consensus" +
               $"&addl_settings=time_period={timePeriod}";
    }

    private static int[] DefaultEpsYears()
    {
        var current = DateTime.UtcNow.Year;
        return [current - 1, current, current + 1, current + 2, current + 3];
    }
}
