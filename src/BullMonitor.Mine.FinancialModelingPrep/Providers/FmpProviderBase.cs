using BullMonitor.Common.Enums;
using BullMonitor.Mine.Abstractions.Providers;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BullMonitor.Mine.FinancialModelingPrep.Providers;

internal abstract class FmpProviderBase(
    IHttpClientFactory httpClientFactory,
    ILogger logger,
    IOptions<FinancialModelingPrepOptions> options)
    : ExternalDataProviderBase<FinancialModelingPrepOptions>(httpClientFactory, options, logger)
{
    internal const string ClientName = "FMP";

    public override ProviderName ProviderName => ProviderName.Fmp;

    protected HttpClient CreateClient() => _httpClientFactory.CreateClient(ClientName);
}
