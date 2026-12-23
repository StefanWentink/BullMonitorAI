using Microsoft.EntityFrameworkCore;
using SignalForge.Application.Sync;
using SignalForge.Infrastructure.Persistence;

namespace SignalForge.Infrastructure.Sync;

/// <summary>Worker-side durable job state transitions. Assumes a single worker instance.</summary>
internal sealed class SyncJobQueue(
    IDbContextFactory<SignalForgeDbContext> ContextFactory,
    TimeProvider TimeProvider) : ISyncJobProgress
{
    internal const int MaximumErrorMessageLength = 2000;

    internal async Task<int> RequeueInterruptedAsync(CancellationToken cancellationToken)
    {
        await using var context = await ContextFactory.CreateDbContextAsync(cancellationToken);
        return await context.SyncJobs
            .Where(job => job.Status == SyncJobStatus.Running)
            .ExecuteUpdateAsync(update => update
                .SetProperty(job => job.Status, SyncJobStatus.Queued)
                .SetProperty(job => job.Stage, "Requeued after worker restart")
                .SetProperty(job => job.StartedAt, (DateTimeOffset?)null), cancellationToken);
    }

    internal async Task<SyncJobRecord?> ClaimNextAsync(CancellationToken cancellationToken)
    {
        await using var context = await ContextFactory.CreateDbContextAsync(cancellationToken);
        var now = TimeProvider.GetUtcNow();
        var candidates = await context.SyncJobs.AsNoTracking()
            .Where(job => job.Status == SyncJobStatus.Queued)
            .OrderBy(job => job.CreatedAt)
            .Take(5)
            .ToListAsync(cancellationToken);

        foreach (var candidate in candidates)
        {
            var claimed = await context.SyncJobs
                .Where(job => job.Id == candidate.Id && job.Status == SyncJobStatus.Queued)
                .ExecuteUpdateAsync(update => update
                    .SetProperty(job => job.Status, SyncJobStatus.Running)
                    .SetProperty(job => job.Stage, "Starting")
                    .SetProperty(job => job.StartedAt, now), cancellationToken);
            if (claimed > 0)
            {
                return candidate;
            }
        }

        return null;
    }

    public async Task ReportProgressAsync(Guid jobId, long completed, long total, string stage, CancellationToken cancellationToken)
    {
        await using var context = await ContextFactory.CreateDbContextAsync(cancellationToken);
        await context.SyncJobs
            .Where(job => job.Id == jobId && job.Status == SyncJobStatus.Running)
            .ExecuteUpdateAsync(update => update
                .SetProperty(job => job.CompletedCount, completed)
                .SetProperty(job => job.TotalCount, total)
                .SetProperty(job => job.Stage, stage), cancellationToken);
    }

    public async Task<bool> IsCancellationRequestedAsync(Guid jobId, CancellationToken cancellationToken)
    {
        await using var context = await ContextFactory.CreateDbContextAsync(cancellationToken);
        return await context.SyncJobs.AnyAsync(job => job.Id == jobId && job.CancellationRequestedAt != null, cancellationToken);
    }

    internal async Task FinishAsync(
        Guid jobId,
        SyncJobStatus status,
        string stage,
        string? errorCode,
        string? errorMessage,
        CancellationToken cancellationToken)
    {
        var now = TimeProvider.GetUtcNow();
        var message = errorMessage is { Length: > MaximumErrorMessageLength } ? errorMessage[..MaximumErrorMessageLength] : errorMessage;
        await using var context = await ContextFactory.CreateDbContextAsync(cancellationToken);
        await context.SyncJobs
            .Where(job => job.Id == jobId && job.Status == SyncJobStatus.Running)
            .ExecuteUpdateAsync(update => update
                .SetProperty(job => job.Status, status)
                .SetProperty(job => job.Stage, stage)
                .SetProperty(job => job.ErrorCode, errorCode)
                .SetProperty(job => job.ErrorMessage, message)
                .SetProperty(job => job.FinishedAt, now), cancellationToken);
    }
}
