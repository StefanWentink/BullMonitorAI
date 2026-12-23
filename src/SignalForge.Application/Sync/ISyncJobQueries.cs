namespace SignalForge.Application.Sync;

public interface ISyncJobQueries
{
    Task<IReadOnlyList<SyncJobView>> ListRecentAsync(int limit, CancellationToken cancellationToken);

    Task<SyncJobView?> GetAsync(Guid id, CancellationToken cancellationToken);
}
