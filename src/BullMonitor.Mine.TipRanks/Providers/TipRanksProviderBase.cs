using BullMonitor.Common.Enums;
using BullMonitor.Mine.Abstractions;
using BullMonitor.Mine.Abstractions.Factories;
using BullMonitor.Mine.Abstractions.Providers;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BullMonitor.Mine.TipRanks.Providers;

internal abstract class TipRanksProviderBase : ExternalDataProviderBase<TipRanksOptions>
{
    internal const string ClientName = "TipRanks";

    protected TipRanksProviderBase(
        IHttpClientFactory httpClientFactory,
        IOptions<TipRanksOptions> options,
        ILogger<TipRanksProviderBase> logger)
        : base(
            httpClientFactory,
            options,
            logger)
    { }

    public override ProviderName ProviderName => ProviderName.TipRanks;

    protected HttpClient CreateClient() => _httpClientFactory.CreateClient(ClientName);

    protected async Task<ProviderResult<TDto>> FetchTipRanksJsonAsync<TDto>(
        HttpClient client, string url, string symbol, CancellationToken cancellationToken)
        where TDto : class
    {
        var result = await FetchJsonAsync<TDto>(client, url, symbol, cancellationToken);
        if (!result.IsNotFound) return result;

        Logger.LogWarning(
            "TipRanks returned an ambiguous HTTP error for {Symbol} at {Url}; the endpoint or symbol may be unavailable",
            symbol, url);
        return ProviderResultFactory.CreateFailure<ProviderResult<TDto>>(
            symbol, ProviderName, $"{result.ErrorMessage} from TipRanks endpoint {url}; symbol availability is unknown");
    }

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
}
