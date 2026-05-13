using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.EF.Services;

/// <summary>
/// Generic Entity Framework implementation of IEntityRepository for data modifications.
/// Uses factory pattern to create DbContext instances on demand.
/// </summary>
/// <typeparam name="T">Entity type</typeparam>
internal sealed class EntityRepositoryService<T>(IEntityRepository<T> Repository)
    : IEntityRepositoryService<T>
    where T : class
{
    public Task<T> Insert(T value, CancellationToken cancellationToken)
        => Repository.Insert(value, cancellationToken);

    public Task<List<T>> Insert(List<T> value, CancellationToken cancellationToken)
        => Repository.Insert(value, cancellationToken);

    public Task<T> Update(T value, CancellationToken cancellationToken)
        => Repository.Update(value, cancellationToken);

    public Task<List<T>> Update(List<T> value, CancellationToken cancellationToken)
        => Repository.Update(value, cancellationToken);

    public Task Delete(T value, CancellationToken cancellationToken)
        => Repository.Delete(value, cancellationToken);

    public Task Delete(List<T> value, CancellationToken cancellationToken)
        => Repository.Delete(value, cancellationToken);
}
