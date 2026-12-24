using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SignalForge.Application.Reference;
using SignalForge.Application.Sync;
using SignalForge.Infrastructure.Finra;
using SignalForge.Infrastructure.Persistence;
using SignalForge.Infrastructure.Sync;

namespace SignalForge.Infrastructure;

public static class SignalForgeServiceCollectionExtensions
{
    private static readonly TimeSpan DefaultPollInterval = TimeSpan.FromSeconds(2);

    /// <summary>Registers the SignalForge database and the job submission and status service.</summary>
    public static IServiceCollection AddSignalForgePersistence(this IServiceCollection services, string connectionString)
    {
        SignalForgeDatabaseTarget.Validate(connectionString);
        services.AddSingleton(TimeProvider.System);
        services.AddDbContextFactory<SignalForgeDbContext>(options => options.UseSqlServer(connectionString));
        services.AddSingleton<SyncJobService>();
        services.AddSingleton<ISyncJobCommands>(provider => provider.GetRequiredService<SyncJobService>());
        services.AddSingleton<ISyncJobQueries>(provider => provider.GetRequiredService<SyncJobService>());
        services.AddSingleton<ISnapshotCheckPlanner, SnapshotCheckPlanner>();
        services.AddSingleton<SnapshotCheckPlanBuilder>();
        services.AddSingleton<ISnapshotCheckStateReader, SnapshotCheckStateReader>();
        services.AddSingleton<SnapshotCheckPlanService>();
        services.AddSingleton<SnapshotCheckPlanRequestService>();
        services.AddSingleton<ISnapshotCheckClaimStore, SnapshotCheckClaimStore>();
        services.AddSingleton<SnapshotCheckClaimService>();
        services.AddSingleton<ISnapshotCheckOutcomeStore, SnapshotCheckOutcomeStore>();
        services.AddSingleton<SnapshotCheckOutcomeService>();
        services.AddSingleton<IReferenceCatalogQueries, ReferenceCatalogQueries>();
        services.AddSingleton<IFinraImportedDateReader, FinraImportedDateReader>();
        services.AddSingleton<ISyncPreviewService, SyncPreviewService>();
        return services;
    }

    /// <summary>Registers the background worker that executes queued sync jobs.</summary>
    public static IServiceCollection AddSignalForgeSyncWorker(
        this IServiceCollection services,
        string connectionString,
        bool migrateOnStartup)
    {
        services.AddSignalForgePersistence(connectionString);
        services.AddHttpClient(FinraDailyFileClient.HttpClientName, client =>
        {
            client.Timeout = TimeSpan.FromMinutes(2);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("SignalForge/0.1 (personal research; github.com/StefanWentink/BullMonitorAI)");
        });
        services.AddSingleton<IFinraDailyFileClient, FinraDailyFileClient>();
        services.AddSingleton<IFinraImportStore, FinraImportStore>();
        services.AddSingleton<SyncJobQueue>();
        services.AddSingleton<ISyncJobProgress>(provider => provider.GetRequiredService<SyncJobQueue>());
        services.AddSingleton<ISyncSourceJob, FinraSyncJob>();
        services.AddSingleton(new SyncWorkerSettings(migrateOnStartup, DefaultPollInterval));
        services.AddHostedService<SyncWorkerService>();
        return services;
    }
}
