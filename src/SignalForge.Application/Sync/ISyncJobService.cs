namespace SignalForge.Application.Sync;

public sealed record SubmitSyncJobRequest(string Source, DateOnly FromDate, DateOnly ToDate);

public enum SubmitSyncJobOutcome
{
    Accepted,
    Invalid,
    Conflict
}

public sealed record SubmitSyncJobResult(
    SubmitSyncJobOutcome Outcome,
    SyncJobView? Job,
    IReadOnlyDictionary<string, string[]> Errors);

public enum CancelSyncJobOutcome
{
    NotFound,
    Requested,
    AlreadyFinished
}

public interface ISyncJobService
{
    Task<SubmitSyncJobResult> SubmitAsync(SubmitSyncJobRequest request, CancellationToken cancellationToken);

    Task<IReadOnlyList<SyncJobView>> ListRecentAsync(int limit, CancellationToken cancellationToken);

    Task<SyncJobView?> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<CancelSyncJobOutcome> RequestCancellationAsync(Guid id, CancellationToken cancellationToken);
}
