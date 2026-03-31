using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace BullMonitor.Mine.ZacksRank.Tests.Providers;

/// <summary>
/// Builds a real <see cref="ServiceProvider"/> with Zacks providers registered,
/// shared across test classes to respect rate-limit state.
/// </summary>
internal sealed class ZacksIntegrationFixture<T> : IDisposable
{
    private readonly ServiceProvider _serviceProvider;

    internal ZacksIntegrationFixture()
    {
        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile("appsettings.Local.json", optional: true)
            .Build();

        var services = new ServiceCollection();

        services.AddLogging(b => b
            .SetMinimumLevel(LogLevel.Debug)
            .AddConsole());

        services.AddZacksRankProviders(configuration);

        _serviceProvider = services.BuildServiceProvider();
    }

    internal T Create() => _serviceProvider.GetRequiredService<T>();

    public void Dispose() => _serviceProvider.Dispose();
}
