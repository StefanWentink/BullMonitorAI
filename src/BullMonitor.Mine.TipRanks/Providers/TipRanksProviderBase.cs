using BullMonitor.Common.Enums;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BullMonitor.Mine.TipRanks.Providers;

internal abstract class TipRanksProviderBase
{
    internal const string ClientName = "TipRanks";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly SemaphoreSlim _rateLimiter = new(1, 1);
    private readonly Queue<DateTime> _requestTimestamps = new();

    protected readonly TipRanksOptions Options;
    protected readonly ILogger Logger;

    protected TipRanksProviderBase(
        IHttpClientFactory httpClientFactory,
        ILogger logger,
        IOptions<TipRanksOptions> options)
    {
        _httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));
        Logger = logger ?? throw new ArgumentNullException(nameof(logger));
        Options = options?.Value ?? throw new ArgumentNullException(nameof(options));
        Options.Validate();
    }

    public virtual ProviderName ProviderName => ProviderName.TipRanks;

    protected HttpClient CreateClient() => _httpClientFactory.CreateClient(ClientName);

    protected string GetCookieHeader()
        => string.IsNullOrWhiteSpace(Options.Cookie)
            ? GenerateBrowserCookie()
            : Options.Cookie;

    private static string GenerateBrowserCookie()
    {
        var now = DateTimeOffset.UtcNow;
        var unixNow = now.ToUnixTimeSeconds();
        var unixMs = now.ToUnixTimeMilliseconds();
        var gaClient = Random.Shared.NextInt64(1_000_000_000L, 9_999_999_999L);
        var gidClient = Random.Shared.NextInt64(1_000_000_000L, 9_999_999_999L);
        var gaFirst = unixNow - Random.Shared.Next(86_400, 2_592_000);

        return $"_ga=GA1.2.{gaClient}.{gaFirst}; "
             + $"_gid=GA1.2.{gidClient}.{unixNow}; "
             + $"D_IID={Guid.NewGuid():D}; "
             + $"D_UID={Guid.NewGuid():D}; "
             + $"D_ZID={Guid.NewGuid():D}; "
             + $"D_ZUID={Guid.NewGuid():D}; "
             + $"D_HID={Guid.NewGuid():D}; "
             + $"tr-experiments-version=1.14; "
             + $"tipranks-experiments=%7b%22Experiments%22%3a%5b%7b%22Name%22%3a%22general_A%22%2c%22Variant%22%3a%22v3%22%2c%22SendAnalytics%22%3afalse%7d%2c%7b%22Name%22%3a%22general_B%22%2c%22Variant%22%3a%22v3%22%2c%22SendAnalytics%22%3afalse%7d%2c%7b%22Name%22%3a%22general_C%22%2c%22Variant%22%3a%22v4%22%2c%22SendAnalytics%22%3afalse%7d%5d%7d; "
             + $"tipranks-experiments-slim=general_A%3av3%7cgeneral_B%3av3%7cgeneral_C%3av4; "
             + $"kvcd={unixMs}; "
             + $"km_vs=1; "
             + $"km_lv={unixNow}";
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
}
