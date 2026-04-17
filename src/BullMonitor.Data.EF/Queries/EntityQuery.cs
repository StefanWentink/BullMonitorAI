using System.Linq.Expressions;
using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace BullMonitor.Data.EF.Queries;

/// <summary>
/// Generic Entity Framework implementation of IEntityQuery for data retrieval.
/// Uses factory pattern to create DbContext instances on demand.
/// </summary>
/// <typeparam name="T">Entity type</typeparam>
internal sealed class EntityQuery<T> : IEntityQuery<T>
    where T : class
{
    private readonly IFactory<BullMonitorDbContext> _dbContextFactory;

    public EntityQuery(IFactory<BullMonitorDbContext> dbContextFactory)
    {
        ArgumentNullException.ThrowIfNull(dbContextFactory);
        _dbContextFactory = dbContextFactory;
    }

    public async Task<List<T>> Get(
        Expression<Func<T, bool>>? condition,
        CancellationToken cancellationToken)
    {
        await using var dbContext = await _dbContextFactory.Create(cancellationToken);

        var query = dbContext.Set<T>().AsQueryable();

        if (condition is not null)
        {
            query = query.Where(condition);
        }

        return await query.ToListAsync(cancellationToken);
    }

    public async Task<List<TValue>> Get<TValue>(
        Expression<Func<T, bool>>? condition,
        Expression<Func<T, TValue>> projection,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(projection);

        await using var dbContext = await _dbContextFactory.Create(cancellationToken);

        var query = dbContext.Set<T>().AsQueryable();

        if (condition is not null)
        {
            query = query.Where(condition);
        }

        return await query
            .Select(projection)
            .ToListAsync(cancellationToken);
    }

    public async Task<T?> Single(
        Expression<Func<T, bool>>? condition,
        CancellationToken cancellationToken)
    {
        await using var dbContext = await _dbContextFactory.Create(cancellationToken);

        var query = dbContext.Set<T>().AsQueryable();

        if (condition is not null)
            query = query.Where(condition);

        return await query.FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<TValue> Single<TValue>(
        Expression<Func<T, bool>>? condition,
        Expression<Func<T, TValue>> projection,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(projection);

        await using var dbContext = await _dbContextFactory.Create(cancellationToken);

        var query = dbContext.Set<T>().AsQueryable();

        if (condition is not null)
            query = query.Where(condition);

        return await query
            .Select(projection)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException($"No entity of type {typeof(T).Name} found matching the condition.");
    }

    public async Task<T?> First<TKey>(
        Expression<Func<T, bool>>? condition,
        Expression<Func<T, TKey>> orderBy,
        bool descending,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(orderBy);

        await using var dbContext = await _dbContextFactory.Create(cancellationToken);

        var query = dbContext.Set<T>().AsQueryable();

        if (condition is not null)
            query = query.Where(condition);

        var ordered = descending
            ? query.OrderByDescending(orderBy)
            : query.OrderBy(orderBy);

        return await ordered.FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<List<T>> Get<TKey>(
        Expression<Func<T, bool>>? condition,
        Expression<Func<T, TKey>> orderBy,
        bool descending,
        int maxCount,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(orderBy);

        await using var dbContext = await _dbContextFactory.Create(cancellationToken);

        var query = dbContext.Set<T>().AsQueryable();

        if (condition is not null)
            query = query.Where(condition);

        var ordered = descending
            ? query.OrderByDescending(orderBy)
            : query.OrderBy(orderBy);

        return await ordered.Take(maxCount).ToListAsync(cancellationToken);
    }

    public async Task<long> Count(
        Expression<Func<T, bool>>? condition,
        CancellationToken cancellationToken)
    {
        await using var dbContext = await _dbContextFactory.Create(cancellationToken);

        var query = dbContext.Set<T>().AsQueryable();

        if (condition is not null)
        {
            query = query.Where(condition);
        }

        return await query.LongCountAsync(cancellationToken);
    }
}
