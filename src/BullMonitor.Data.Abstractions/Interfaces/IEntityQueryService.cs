using System.Linq.Expressions;

namespace BullMonitor.Data.Abstractions.Interfaces;

/// <summary>
/// Service interface for querying entities from the data store.
/// This is the public-facing service interface that should be used by business logic.
/// Inherits all query methods from IEntityQuery.
/// </summary>
/// <typeparam name="T">Entity type</typeparam>
public interface IEntityQueryService<T>
        where T : class
{
    Task<List<T>> Get(
        Expression<Func<T, bool>>? condition,
        CancellationToken cancellationToken);

    Task<List<TValue>> Get<TValue>(
        Expression<Func<T, bool>>? condition,
        Expression<Func<T, TValue>> projection,
        CancellationToken cancellationToken);

    /// <summary>
    /// Returns the first match, or <see langword="null"/> when nothing is found.
    /// </summary>
    Task<T?> Single(
        Expression<Func<T, bool>>? condition,
        CancellationToken cancellationToken);

    Task<TValue> Single<TValue>(
        Expression<Func<T, bool>>? condition,
        Expression<Func<T, TValue>> projection,
        CancellationToken cancellationToken);

    /// <summary>
    /// Returns the first or last record by the given ordering, or <see langword="null"/> when nothing is found.
    /// </summary>
    Task<T?> First<TKey>(
        Expression<Func<T, bool>>? condition,
        Expression<Func<T, TKey>> orderBy,
        bool descending,
        CancellationToken cancellationToken);

    Task<long> Count(
        Expression<Func<T, bool>>? condition,
        CancellationToken cancellationToken);
}
