using System.Linq.Expressions;
using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.EF.Services;

/// <summary>
/// Thin service wrapper that delegates to <see cref="IEntityQuery{T}"/>.
/// </summary>
internal sealed class EntityQueryService<T>(IEntityQuery<T> Query)
    : IEntityQueryService<T>
    where T : class
{
    public Task<List<TProjection>> Get<TProjection>(
        IQueryCommand<T, TProjection> command,
        CancellationToken cancellationToken)
        => Query.Get(command, cancellationToken);

    public Task<TProjection?> Single<TProjection>(
        IQueryCommand<T, TProjection> command,
        CancellationToken cancellationToken)
        => Query.Single(command, cancellationToken);

    public Task<TProjection?> First<TProjection>(
        IQueryCommand<T, TProjection> command,
        CancellationToken cancellationToken)
        => Query.First(command, cancellationToken);

    public Task<long> Count(
        Expression<Func<T, bool>>? condition,
        CancellationToken cancellationToken)
        => Query.Count(condition, cancellationToken);
}
