using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SignalForge.Application.Sync;
using SignalForge.Infrastructure.Persistence;

namespace SignalForge.Infrastructure.Sync;

internal sealed class SyncWorkerService(
    IDbContextFactory<SignalForgeDbContext> ContextFactory,
    SyncJobQueue Queue,
    IEnumerable<ISyncSourceJob> SourceJobs,
    SyncWorkerSettings Settings,
    ILogger<SyncWorkerService> Logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var initialized = false;
        using var timer = new PeriodicTimer(Settings.PollInterval);
        do
        {
            try
            {
                initialized = initialized || await InitializeAsync(stoppingToken);
                await DrainQueueAsync(stoppingToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
            {
                Logger.LogError(exception, "Sync worker iteration failed; retrying after the poll interval.");
            }
        }
        while (await WaitForNextTickAsync(timer, stoppingToken));
    }

    private static async Task<bool> WaitForNextTickAsync(PeriodicTimer timer, CancellationToken stoppingToken)
    {
        try
        {
            return await timer.WaitForNextTickAsync(stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    private async Task<bool> InitializeAsync(CancellationToken stoppingToken)
    {
        if (Settings.MigrateOnStartup)
        {
            await using var context = await ContextFactory.CreateDbContextAsync(stoppingToken);
            await context.Database.MigrateAsync(stoppingToken);
            Logger.LogInformation("SignalForge database migrations applied.");
        }

        var requeued = await Queue.RequeueInterruptedAsync(stoppingToken);
        if (requeued > 0)
        {
            Logger.LogWarning("Requeued {Count} job(s) interrupted by a worker restart.", requeued);
        }

        return true;
    }

    private async Task DrainQueueAsync(CancellationToken stoppingToken)
    {
        while (await Queue.ClaimNextAsync(stoppingToken) is { } job)
        {
            await RunJobAsync(job, stoppingToken);
        }
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "A job runner must record any unexpected failure as a failed job instead of crashing the worker; the exception is logged.")]
    private async Task RunJobAsync(SyncJobRecord job, CancellationToken stoppingToken)
    {
        Logger.LogInformation("Starting sync job {JobId} for {Source}.", job.Id, job.Source);
        SyncJobOutcome outcome;
        try
        {
            var sourceJob = SourceJobs.FirstOrDefault(candidate => candidate.Source == job.Source);
            outcome = sourceJob is null
                ? new SyncJobOutcome(SyncJobStatus.Failed, "Unsupported source", "UnsupportedSource", $"No worker handles source '{job.Source}'.")
                : await sourceJob.RunAsync(job, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            Logger.LogInformation("Sync job {JobId} interrupted by shutdown; it will be requeued on restart.", job.Id);
            throw;
        }
        catch (FormatException exception)
        {
            outcome = new SyncJobOutcome(SyncJobStatus.Failed, "Source data rejected", "InvalidSourceData", exception.Message);
        }
        catch (HttpRequestException exception)
        {
            outcome = new SyncJobOutcome(SyncJobStatus.Failed, "Source unavailable", "SourceUnavailable", exception.Message);
        }
        catch (Exception exception)
        {
            Logger.LogError(exception, "Sync job {JobId} failed unexpectedly.", job.Id);
            outcome = new SyncJobOutcome(SyncJobStatus.Failed, "Unexpected error", "UnexpectedError", "An unexpected error occurred; see worker logs.");
        }

        await Queue.FinishAsync(job.Id, outcome.Status, outcome.Stage, outcome.ErrorCode, outcome.ErrorMessage, CancellationToken.None);
        Logger.LogInformation("Sync job {JobId} finished as {Status}.", job.Id, outcome.Status);
    }
}

internal sealed record SyncWorkerSettings(bool MigrateOnStartup, TimeSpan PollInterval);
