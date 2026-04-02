using BullMonitor.Common.Enums;
using BullMonitor.Common.Utilities;
using BullMonitor.Mine.Abstractions.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BullMonitor.Mine.Zacks.Providers;

internal abstract class ZacksProviderBase : IExternalDataProvider
{
    internal const string QuoteFeedClientName = "ZacksQuoteFeed";
    internal const string ChartDataClientName = "ZacksChartData";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly SemaphoreSlim _rateLimiter = new(1, 1);
    private readonly Queue<DateTime> _requestTimestamps = new();

    protected readonly ZacksOptions Options;
    protected readonly ILogger Logger;

    protected ZacksProviderBase(
        IHttpClientFactory httpClientFactory,
        ILogger logger,
        IOptions<ZacksOptions> options)
    {
        _httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));
        Logger = logger ?? throw new ArgumentNullException(nameof(logger));
        Options = options?.Value ?? throw new ArgumentNullException(nameof(options));
        Options.Validate();
    }
    public virtual ProviderName ProviderName => ProviderName.ZacksRank;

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

    protected async Task EnforceRateLimit(CancellationToken cancellationToken)
    {
        await _rateLimiter.WaitAsync(cancellationToken);
        try
        {
            var now = DateTime.UtcNow;
            var oneMinuteAgo = now.AddMinutes(-1);

            while (_requestTimestamps.Count > 0 && _requestTimestamps.Peek() < oneMinuteAgo)
                _requestTimestamps.Dequeue();

            if (_requestTimestamps.Count >= Options.MaxRequestsPerMinute)
            {
                var oldestRequest = _requestTimestamps.Peek();
                var waitTime = oldestRequest.AddMinutes(1) - now;

                if (waitTime > TimeSpan.Zero)
                {
                    Logger.LogInformation("Rate limit reached. Waiting {WaitTime}ms", waitTime.TotalMilliseconds);
                    await Task.Delay(waitTime, cancellationToken);
                }
            }

            _requestTimestamps.Enqueue(now);
        }
        finally
        {
            _rateLimiter.Release();
        }
    }

    private static int[] DefaultEpsYears()
    {
        var current = DateTime.UtcNow.Year;
        return [current - 1, current, current + 1, current + 2, current + 3];
    }
}
