namespace SignalForge.Application.Sync;

public interface ISyncJobCommands
{
    Task<SubmitSyncJobResult> SubmitAsync(SubmitSyncJobRequest request, CancellationToken cancellationToken);

    Task<CancelSyncJobOutcome> RequestCancellationAsync(Guid id, CancellationToken cancellationToken);
}
