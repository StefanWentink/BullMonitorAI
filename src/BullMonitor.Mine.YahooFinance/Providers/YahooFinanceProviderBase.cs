using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BullMonitor.Mine.YahooFinance.Providers;

using BullMonitor.Common.Enums;
using BullMonitor.Common.Interfaces;
using BullMonitor.Mine.YahooFinance.Services;

internal abstract class YahooFinanceProviderBase(
    IHttpClientFactory httpClientFactory,
    ILogger logger,
    IOptions<YahooFinanceOptions> options,
    IDateTimeProvider dateTimeProvider,
    YahooCrumbService crumbService)
{
    internal const string ClientName = "YahooFinance";

    private readonly IHttpClientFactory _httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));
    private readonly SemaphoreSlim _rateLimiter = new(1, 1);
    private readonly Queue<DateTime> _requestTimestamps = new();

    protected readonly YahooFinanceOptions Options = options?.Value ?? throw new ArgumentNullException(nameof(options));
    protected readonly ILogger Logger = logger ?? throw new ArgumentNullException(nameof(logger));
    protected readonly IDateTimeProvider DateTimeProvider = dateTimeProvider ?? throw new ArgumentNullException(nameof(dateTimeProvider));
    protected readonly YahooCrumbService CrumbService = crumbService ?? throw new ArgumentNullException(nameof(crumbService));

    public virtual ProviderName ProviderName => ProviderName.YahooFinance;

    protected HttpClient CreateClient() => _httpClientFactory.CreateClient(ClientName);

    protected async Task EnforceRateLimit(CancellationToken cancellationToken)
    {
        await _rateLimiter.WaitAsync(cancellationToken);
        try
        {
            var now = DateTimeProvider.UtcNow.UtcDateTime;
            var oneMinuteAgo = now.AddMinutes(-1);

            while (_requestTimestamps.Count > 0 && _requestTimestamps.Peek() < oneMinuteAgo)
            {
                _requestTimestamps.Dequeue();
            }

            if (_requestTimestamps.Count >= Options.MaxRequestsPerMinute)
            {
                var oldestRequest = _requestTimestamps.Peek();
                var waitTime = oldestRequest.AddMinutes(1) - now;

                if (waitTime > TimeSpan.Zero)
                {
                    Logger
                        .LogInformation(
                            "Rate limit reached. {RequestCount} requests send. Waiting {WaitTime}ms",
                            _requestTimestamps.Count,
                            waitTime.TotalMilliseconds);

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
}
