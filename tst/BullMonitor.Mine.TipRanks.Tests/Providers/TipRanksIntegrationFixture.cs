using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace BullMonitor.Mine.TipRanks.Tests.Providers;

/// <summary>
/// Builds a real <see cref="ServiceProvider"/> with the TipRanks providers registered.
/// Shared across the entire test collection so rate-limit state is respected.
/// </summary>
internal class TipRanksProviderIntegrationFixture<T> : IDisposable
{
    private readonly ServiceProvider _serviceProvider;

    internal TipRanksProviderIntegrationFixture()
    {
        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile("appsettings.Local.json", optional: true)
            .Build();

        var services = new ServiceCollection();

        services
            .AddLogging(b => b
                .SetMinimumLevel(LogLevel.Debug)
                .AddConsole());

        services.AddTipRanksProviders(configuration);

        _serviceProvider = services.BuildServiceProvider();
    }

    internal T Create()
    {
        return _serviceProvider.GetRequiredService<T>();
    }

    public void Dispose() => _serviceProvider.Dispose();
}
