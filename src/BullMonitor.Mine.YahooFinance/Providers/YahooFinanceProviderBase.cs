using BullMonitor.Common.Enums;
using BullMonitor.Common.Interfaces;
using BullMonitor.Mine.Abstractions.Providers;
using BullMonitor.Mine.YahooFinance.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BullMonitor.Mine.YahooFinance.Providers;

internal abstract class YahooFinanceProviderBase(
    IHttpClientFactory httpClientFactory,
    ILogger logger,
    IOptions<YahooFinanceOptions> options,
    IDateTimeProvider dateTimeProvider,
    IYahooCrumbService crumbService)
    : ExternalDataProviderBase<YahooFinanceOptions>(httpClientFactory, options, logger)
{
    internal const string ClientName = "YahooFinance";

    protected readonly IDateTimeProvider DateTimeProvider = dateTimeProvider ?? throw new ArgumentNullException(nameof(dateTimeProvider));
    protected readonly IYahooCrumbService CrumbService = crumbService ?? throw new ArgumentNullException(nameof(crumbService));

    public override ProviderName ProviderName => ProviderName.YahooFinance;

    protected HttpClient CreateClient() => _httpClientFactory.CreateClient(ClientName);
}
