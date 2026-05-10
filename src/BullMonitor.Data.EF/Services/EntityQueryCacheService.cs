using System.Linq.Expressions;
using BullMonitor.Data.Abstractions.Commands;
using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.EF.Services;

/// <summary>
/// Cached Entity Framework service wrapper for IEntityQuery.
/// Loads all entities into memory on first access and serves subsequent queries from cache.
/// Ideal for reference data that doesn't change during execution (Currency, Sector, Industry, etc.).
/// DO NOT USE for frequently changing data like StockPrice or StockRating.
/// </summary>
internal sealed class EntityQueryCacheService<T>(IEntityQuery<T> query) : IEntityQueryService<T>
    where T : class
{
    private readonly Lock _lock = new();
    private Task<List<T>>? _cacheTask;

    private Task<List<T>> EnsureCacheTask()
    {
        lock (_lock)
        {
            if (_cacheTask is null
                || _cacheTask.IsFaulted
                || _cacheTask.IsCanceled
                || (_cacheTask.IsCompletedSuccessfully && _cacheTask.Result.Count == 0))
            {
                _cacheTask = query.Get(new QueryCommand<T>(), CancellationToken.None);
            }
            return _cacheTask;
        }
    }

    private async Task<List<T>> GetCache(CancellationToken cancellationToken)
        => await EnsureCacheTask().WaitAsync(cancellationToken);

    public async Task<List<TProjection>> Get<TProjection>(
        IQueryCommand<T, TProjection> command,
        CancellationToken cancellationToken)
    {
        var items = await ApplyFilters(command, cancellationToken);
        var projection = command.Projection.Compile();
        return items.Select(projection).ToList();
    }

    public async Task<TProjection?> Single<TProjection>(
        IQueryCommand<T, TProjection> command,
        CancellationToken cancellationToken)
    {
        var items = await ApplyFilters(command, cancellationToken);
        var projection = command.Projection.Compile();
        var item = items.FirstOrDefault();
        return item is null ? default : projection(item);
    }

    public async Task<TProjection?> First<TProjection>(
        IQueryCommand<T, TProjection> command,
        CancellationToken cancellationToken)
    {
        var items = await ApplyFilters(command, cancellationToken);
        var projection = command.Projection.Compile();
        var item = items.FirstOrDefault();
        return item is null ? default : projection(item);
    }

    public async Task<long> Count(
        Expression<Func<T, bool>>? condition,
        CancellationToken cancellationToken)
    {
        var cache = await GetCache(cancellationToken);
        return condition is null ? cache.LongCount() : cache.Where(condition.Compile()).LongCount();
    }

    private async Task<IEnumerable<T>> ApplyFilters<TProjection>(
        IQueryCommand<T, TProjection> command,
        CancellationToken cancellationToken)
    {
        var cache = await GetCache(cancellationToken);
        IEnumerable<T> items = cache;

        foreach (var condition in command.Conditions)
            items = items.Where(condition.Compile());

        // Apply ordering
        IOrderedEnumerable<T>? ordered = null;
        foreach (var (descending, orderExpression) in command.Orders)
        {
            var compiled = orderExpression.Compile();
            ordered = ordered is null
                ? (descending ? items.OrderByDescending(compiled) : items.OrderBy(compiled))
                : (descending ? ordered.ThenByDescending(compiled) : ordered.ThenBy(compiled));
        }

        if (ordered is not null)
            items = ordered;

        if (command.Skip > 0)
            items = items.Skip(command.Skip);

        if (command.Take > 0)
            items = items.Take(command.Take);

        return items;
    }
}
