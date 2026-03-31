using System.Linq.Expressions;
using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.EF.Services;

/// <summary>
/// Generic Entity Framework service wrapper for IEntityQuery.
/// Delegates all operations to the underlying IEntityQuery implementation.
/// Implements IEntityQueryService which inherits from IEntityQuery.
/// </summary>
/// <typeparam name="T">Entity type</typeparam>
internal sealed class EntityQueryService<T>(IEntityQuery<T> Query)
    : IEntityQueryService<T>
    where T : class
{
    public Task<List<T>> Get(Expression<Func<T, bool>>? condition, CancellationToken cancellationToken)
        => Query.Get(condition, cancellationToken);

    public Task<List<TValue>> Get<TValue>(
        Expression<Func<T, bool>>? condition,
        Expression<Func<T, TValue>> projection,
        CancellationToken cancellationToken)
        => Query.Get(condition, projection, cancellationToken);

    public Task<T> Single(Expression<Func<T, bool>>? condition, CancellationToken cancellationToken)
        => Query.Single(condition, cancellationToken);

    public Task<TValue> Single<TValue>(
        Expression<Func<T, bool>>? condition,
        Expression<Func<T, TValue>> projection,
        CancellationToken cancellationToken)
        => Query.Single(condition, projection, cancellationToken);

    public Task<T?> First<TKey>(
        Expression<Func<T, bool>>? condition,
        Expression<Func<T, TKey>> orderBy,
        bool descending,
        CancellationToken cancellationToken)
        => Query.First(condition, orderBy, descending, cancellationToken);

    public Task<long> Count(Expression<Func<T, bool>>? condition, CancellationToken cancellationToken)
        => Query.Count(condition, cancellationToken);
}
