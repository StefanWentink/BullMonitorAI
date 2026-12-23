namespace SignalForge.Infrastructure.Sync;

internal interface ISyncJobProgress
{
    Task ReportProgressAsync(Guid jobId, long completed, long total, string stage, CancellationToken cancellationToken);

    Task<bool> IsCancellationRequestedAsync(Guid jobId, CancellationToken cancellationToken);
}
