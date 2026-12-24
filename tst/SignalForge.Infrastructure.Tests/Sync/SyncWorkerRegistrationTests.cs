using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using SignalForge.Application.Sync;
using SignalForge.Infrastructure.Finra;
using SignalForge.Infrastructure.Persistence;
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
        var snapshotPlanner = provider.GetRequiredService<ISnapshotCheckPlanner>();
        var snapshotPlanBuilder = provider.GetRequiredService<SnapshotCheckPlanBuilder>();
        var snapshotStateReader = provider.GetRequiredService<ISnapshotCheckStateReader>();
        var snapshotPlanService = provider.GetRequiredService<SnapshotCheckPlanService>();
        var snapshotClaimStore = provider.GetRequiredService<ISnapshotCheckClaimStore>();
        var snapshotClaimService = provider.GetRequiredService<SnapshotCheckClaimService>();
        var snapshotOutcomeStore = provider.GetRequiredService<ISnapshotCheckOutcomeStore>();
        var snapshotOutcomeService = provider.GetRequiredService<SnapshotCheckOutcomeService>();

        jobs.Should().ContainSingle().Which.Should().BeOfType<FinraSyncJob>();
        progress.Should().BeSameAs(provider.GetRequiredService<SyncJobQueue>());
        commands.Should().BeSameAs(queries);
        snapshotPlanner.Should().BeOfType<SnapshotCheckPlanner>();
        snapshotPlanBuilder.Should().NotBeNull();
        snapshotStateReader.Should().BeOfType<SnapshotCheckStateReader>();
        snapshotPlanService.Should().NotBeNull();
        snapshotClaimStore.Should().BeOfType<SnapshotCheckClaimStore>();
        snapshotClaimService.Should().NotBeNull();
        snapshotOutcomeStore.Should().BeOfType<SnapshotCheckOutcomeStore>();
        snapshotOutcomeService.Should().NotBeNull();
    }
}
