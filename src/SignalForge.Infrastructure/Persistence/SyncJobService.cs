using Microsoft.EntityFrameworkCore;
using SignalForge.Application.Sync;

namespace SignalForge.Infrastructure.Persistence;

internal sealed class SyncJobService(
    IDbContextFactory<SignalForgeDbContext> ContextFactory,
    TimeProvider TimeProvider) : ISyncJobCommands, ISyncJobQueries
{
    private const int MaximumListLimit = 100;

    public async Task<SubmitSyncJobResult> SubmitAsync(SubmitSyncJobRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var now = TimeProvider.GetUtcNow();
        var errors = SyncJobRequestValidator.Validate(request, DateOnly.FromDateTime(now.UtcDateTime));
        if (errors.Count > 0)
        {
            return new SubmitSyncJobResult(SubmitSyncJobOutcome.Invalid, null, errors);
        }

        var job = new SyncJobRecord
        {
            Id = Guid.NewGuid(),
            Source = request.Source,
            Status = SyncJobStatus.Queued,
            Stage = "Queued",
            FromDate = request.FromDate,
            ToDate = request.ToDate,
            CreatedAt = now
        };

        await using var context = await ContextFactory.CreateDbContextAsync(cancellationToken);
        context.SyncJobs.Add(job);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            if (!await HasActiveJobAsync(request.Source, cancellationToken))
            {
                throw;
            }

            return new SubmitSyncJobResult(
                SubmitSyncJobOutcome.Conflict,
                null,
                new Dictionary<string, string[]> { [nameof(request.Source)] = ["A job for this source is already queued or running."] });
        }

        return new SubmitSyncJobResult(SubmitSyncJobOutcome.Accepted, job.ToView(), errors);
    }

    public async Task<IReadOnlyList<SyncJobView>> ListRecentAsync(int limit, CancellationToken cancellationToken)
    {
        var take = Math.Clamp(limit, 1, MaximumListLimit);
        await using var context = await ContextFactory.CreateDbContextAsync(cancellationToken);
        var jobs = await context.SyncJobs.AsNoTracking()
            .OrderByDescending(job => job.CreatedAt)
            .Take(take)
            .ToListAsync(cancellationToken);
        return [.. jobs.Select(job => job.ToView())];
    }

    public async Task<SyncJobView?> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var context = await ContextFactory.CreateDbContextAsync(cancellationToken);
        var job = await context.SyncJobs.AsNoTracking().FirstOrDefaultAsync(candidate => candidate.Id == id, cancellationToken);
        return job?.ToView();
    }

    public async Task<CancelSyncJobOutcome> RequestCancellationAsync(Guid id, CancellationToken cancellationToken)
    {
        var now = TimeProvider.GetUtcNow();
        await using var context = await ContextFactory.CreateDbContextAsync(cancellationToken);

        var cancelledQueued = await context.SyncJobs
            .Where(job => job.Id == id && job.Status == SyncJobStatus.Queued)
            .ExecuteUpdateAsync(update => update
                .SetProperty(job => job.Status, SyncJobStatus.Cancelled)
                .SetProperty(job => job.Stage, "Cancelled before start")
                .SetProperty(job => job.CancellationRequestedAt, now)
                .SetProperty(job => job.FinishedAt, now), cancellationToken);
        if (cancelledQueued > 0)
        {
            return CancelSyncJobOutcome.Requested;
        }

        var requestedRunning = await context.SyncJobs
            .Where(job => job.Id == id && job.Status == SyncJobStatus.Running)
            .ExecuteUpdateAsync(update => update.SetProperty(job => job.CancellationRequestedAt, now), cancellationToken);
        if (requestedRunning > 0)
        {
            return CancelSyncJobOutcome.Requested;
        }

        return await context.SyncJobs.AnyAsync(job => job.Id == id, cancellationToken)
            ? CancelSyncJobOutcome.AlreadyFinished
            : CancelSyncJobOutcome.NotFound;
    }

    private async Task<bool> HasActiveJobAsync(string source, CancellationToken cancellationToken)
    {
        await using var context = await ContextFactory.CreateDbContextAsync(cancellationToken);
        return await context.SyncJobs.AnyAsync(
            job => job.Source == source && (job.Status == SyncJobStatus.Queued || job.Status == SyncJobStatus.Running),
            cancellationToken);
    }
}
