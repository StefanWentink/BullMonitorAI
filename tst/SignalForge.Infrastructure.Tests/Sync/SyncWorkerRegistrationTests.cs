using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using SignalForge.Application.Sync;
using SignalForge.Infrastructure.Finra;
using SignalForge.Infrastructure.Sync;
using Xunit;

namespace SignalForge.Infrastructure.Tests.Sync;

public sealed class SyncWorkerRegistrationTests
{
    [Fact]
    public void AddSignalForgeSyncWorker_ResolvesFinraJobAndSharedProgressQueue()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSignalForgeSyncWorker("Server=registration.invalid;Database=SignalForge;Integrated Security=true", false);
        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

        var jobs = provider.GetServices<ISyncSourceJob>();
        var progress = provider.GetRequiredService<ISyncJobProgress>();
        var commands = provider.GetRequiredService<ISyncJobCommands>();
        var queries = provider.GetRequiredService<ISyncJobQueries>();

        jobs.Should().ContainSingle().Which.Should().BeOfType<FinraSyncJob>();
        progress.Should().BeSameAs(provider.GetRequiredService<SyncJobQueue>());
        commands.Should().BeSameAs(queries);
    }
}
