using SignalForge.Application.Sync;

namespace SignalForge.Infrastructure.Persistence;

internal static class SyncJobRecordExtensions
{
    internal static SyncJobView ToView(this SyncJobRecord job) => new(
        job.Id,
        job.Source,
        job.Status,
        job.Stage,
        job.CompletedCount,
        job.TotalCount,
        job.FromDate,
        job.ToDate,
        job.CreatedAt,
        job.StartedAt,
        job.FinishedAt,
        job.CancellationRequestedAt is not null,
        job.ErrorCode,
        job.ErrorMessage);
}
