using BullMonitor.Common.Enums;
using BullMonitor.Mine.Abstractions.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BullMonitor.Mine.FinancialModelingPrep.Providers;

internal abstract class FmpProviderBase : IExternalDataProvider
{
    internal const string ClientName = "FMP";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly SemaphoreSlim _rateLimiter = new(1, 1);
    private readonly Queue<DateTime> _requestTimestamps = new();

    protected readonly FinancialModelingPrepOptions Options;
    protected readonly ILogger Logger;

    public virtual ProviderName ProviderName => ProviderName.Fmp;

    protected FmpProviderBase(
        IHttpClientFactory httpClientFactory,
        ILogger logger,
        IOptions<FinancialModelingPrepOptions> options)
    {
        _httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));
        Logger = logger ?? throw new ArgumentNullException(nameof(logger));
        Options = options?.Value ?? throw new ArgumentNullException(nameof(options));
        Options.Validate();
    }

    protected HttpClient CreateClient() => _httpClientFactory.CreateClient(ClientName);

    protected async Task EnforceRateLimit(CancellationToken cancellationToken)
    {
        await _rateLimiter.WaitAsync(cancellationToken);
        try
        {
            var now = DateTime.UtcNow;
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
}
