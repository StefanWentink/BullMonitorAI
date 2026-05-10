using System.Linq.Expressions;

namespace BullMonitor.Data.Abstractions.Interfaces;

/// <summary>
/// Service interface for querying entities from the data store.
/// This is the public-facing service interface that should be used by business logic.
/// Mirrors <see cref="IEntityQuery{T}"/> — all complex query parameters are
/// encapsulated in <see cref="IQueryCommand{T,TProjection}"/>.
/// </summary>
public interface IEntityQueryService<T>
    where T : class
{
    Task<List<TProjection>> Get<TProjection>(
        IQueryCommand<T, TProjection> command,
        CancellationToken cancellationToken);

    Task<TProjection?> Single<TProjection>(
        IQueryCommand<T, TProjection> command,
        CancellationToken cancellationToken);

    Task<TProjection?> First<TProjection>(
        IQueryCommand<T, TProjection> command,
        CancellationToken cancellationToken);

    Task<long> Count(
        Expression<Func<T, bool>>? condition,
        CancellationToken cancellationToken);
}
