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
