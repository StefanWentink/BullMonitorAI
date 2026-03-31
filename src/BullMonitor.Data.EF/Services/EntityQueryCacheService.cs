using System.Linq.Expressions;
using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.EF.Services;

/// <summary>
/// Cached Entity Framework service wrapper for IEntityQuery.
/// Loads all entities into memory on first access and serves subsequent queries from cache.
/// Ideal for reference data that doesn't change during execution (Currency, Sector, Industry, etc.).
/// DO NOT USE for frequently changing data like StockPrice or StockRating.
/// </summary>
/// <typeparam name="T">Entity type</typeparam>
internal sealed class EntityQueryCacheService<T>(IEntityQuery<T> query) : IEntityQueryService<T>
    where T : class
{
    private readonly Lock _lock = new();
    private Task<List<T>>? _cacheTask;

    // Starts a new DB load if: no task yet, previous task faulted/cancelled, or last result was empty (V1: empty = retry).
    private Task<List<T>> EnsureCacheTask()
    {
        lock (_lock)
        {
            if (_cacheTask is null
                || _cacheTask.IsFaulted
                || _cacheTask.IsCanceled
                || (_cacheTask.IsCompletedSuccessfully && _cacheTask.Result.Count == 0))
            {
                _cacheTask = query.Get(null, CancellationToken.None);
            }
            return _cacheTask;
        }
    }

    private async Task<List<T>> GetCache(CancellationToken cancellationToken)
        => await EnsureCacheTask().WaitAsync(cancellationToken);

    public async Task<List<T>> Get(
        Expression<Func<T, bool>>? condition,
        CancellationToken cancellationToken) =>
        [.. (await GetFiltered(condition, cancellationToken))];

    public async Task<List<TValue>> Get<TValue>(
        Expression<Func<T, bool>>? condition,
        Expression<Func<T, TValue>> projection,
        CancellationToken cancellationToken) =>
        [.. (await GetFiltered<TValue>(condition, projection, cancellationToken))];

    public async Task<T> Single(
        Expression<Func<T, bool>>? condition,
        CancellationToken cancellationToken)
        => (await GetFiltered(condition, cancellationToken)).Single();

    public async Task<TValue> Single<TValue>(
        Expression<Func<T, bool>>? condition,
        Expression<Func<T, TValue>> projection,
        CancellationToken cancellationToken)
        => (await GetFiltered<TValue>(condition, projection, cancellationToken)).Single();

    public async Task<T?> First<TKey>(
        Expression<Func<T, bool>>? condition,
        Expression<Func<T, TKey>> orderBy,
        bool descending,
        CancellationToken cancellationToken)
    {
        var items = await GetFiltered(condition, cancellationToken);
        var compiled = orderBy.Compile();
        var ordered = descending
            ? items.OrderByDescending(compiled)
            : items.OrderBy(compiled);
        return ordered.FirstOrDefault();
    }

    public async Task<long> Count(
        Expression<Func<T, bool>>? condition,
        CancellationToken cancellationToken)
        => (await GetFiltered(condition, cancellationToken)).LongCount();

    private async Task<IEnumerable<T>> GetFiltered(
        Expression<Func<T, bool>>? condition,
        CancellationToken cancellationToken)
    {
        var cache = await GetCache(cancellationToken);

        return condition is null
            ? cache
            : cache.Where(condition.Compile());
    }

    private async Task<IEnumerable<TValue>> GetFiltered<TValue>(
        Expression<Func<T, bool>>? condition,
        Expression<Func<T, TValue>> projection,
        CancellationToken cancellationToken) =>
        (await GetFiltered(condition, cancellationToken))
            .Select(projection.Compile());
}
