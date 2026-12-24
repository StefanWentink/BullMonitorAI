namespace SignalForge.Application.Sync;

public interface ISnapshotCheckStateReader
{
    Task<IReadOnlyList<SnapshotCheckState>> ReadAsync(
        IReadOnlyCollection<SnapshotCheckScope> scopes,
        CancellationToken cancellationToken);
}
