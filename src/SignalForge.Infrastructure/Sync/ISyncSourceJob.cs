using SignalForge.Application.Sync;

namespace SignalForge.Infrastructure.Sync;

internal sealed record SyncJobOutcome(SyncJobStatus Status, string Stage, string? ErrorCode = null, string? ErrorMessage = null);

internal interface ISyncSourceJob
{
    string Source { get; }

    Task<SyncJobOutcome> RunAsync(Persistence.SyncJobRecord job, CancellationToken cancellationToken);
}
