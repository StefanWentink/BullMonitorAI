using BullMonitor.Common.Enums;
using BullMonitor.Mine.Abstractions.Providers;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BullMonitor.Mine.Finviz.Providers;

/// <summary>
/// Base class for all Finviz providers.
/// Provides the named HTTP client factory and the <see cref="ProviderName"/> override.
/// </summary>
internal abstract class FinvizProviderBase(
    IHttpClientFactory httpClientFactory,
    IOptions<FinvizOptions> options,
    ILogger<FinvizProviderBase> logger)
    : ExternalDataProviderBase<FinvizOptions>(httpClientFactory, options, logger)
{
    internal const string ClientName = "FinvizApi";

    public override ProviderName ProviderName => ProviderName.Finviz;

    protected HttpClient CreateClient() => _httpClientFactory.CreateClient(ClientName);
}
