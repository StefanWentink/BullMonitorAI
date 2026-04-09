using BullMonitor.Common.Enums;
using BullMonitor.Mine.Abstractions.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BullMonitor.Mine.Zacks.Providers;

public abstract class ExternalDataProviderBase<TOptions> : IExternalDataProvider
    where TOptions : class, IExternalDataProviderOptions
{
    protected readonly IHttpClientFactory _httpClientFactory;
    private readonly SemaphoreSlim _rateLimiter = new(1, 1);
    private readonly Queue<DateTime> _requestTimestamps = new();

    protected readonly TOptions Options;
    protected readonly ILogger<ExternalDataProviderBase<TOptions>> Logger;

    protected ExternalDataProviderBase(
        IHttpClientFactory httpClientFactory,
        IOptions<TOptions> options,
        ILogger<ExternalDataProviderBase<TOptions>> logger)
    {
        _httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));
        Logger = logger ?? throw new ArgumentNullException(nameof(logger));
        Options = options?.Value ?? throw new ArgumentNullException(nameof(options));
        Options.Validate();
    }
    public abstract ProviderName ProviderName { get; }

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
}
