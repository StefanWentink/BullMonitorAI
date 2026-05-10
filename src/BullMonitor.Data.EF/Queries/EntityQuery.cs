using System.Linq.Expressions;
using BullMonitor.Common.Interfaces;
using BullMonitor.Data.Abstractions.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace BullMonitor.Data.EF.Queries;

/// <summary>
/// Generic Entity Framework implementation of <see cref="IEntityQuery{T}"/>.
/// Builds an <see cref="IQueryable{T}"/> from <see cref="IQueryCommand{T,TProjection}"/>
/// and executes it against a fresh <see cref="BullMonitorDbContext"/>.
/// </summary>
internal sealed class EntityQuery<T>(IFactory<BullMonitorDbContext> DbContextFactory)
    : IEntityQuery<T>
    where T : class
{
    /// <summary>Threshold above which EF Core uses split queries to avoid cartesian explosion.</summary>
    private const int SplitQueryIncludeThreshold = 2;

    public async Task<List<TProjection>> Get<TProjection>(
        IQueryCommand<T, TProjection> command,
        CancellationToken cancellationToken)
    {
        await using var db = await DbContextFactory.Create(cancellationToken);
        var query = BuildQuery(db, command);

        return await query
            .Select(command.Projection)
            .ToListAsync(cancellationToken);
    }

    public Task<TProjection?> Single<TProjection>(
        IQueryCommand<T, TProjection> command,
        CancellationToken cancellationToken)
        => FirstOrDefaultAsync(command, cancellationToken);

    public Task<TProjection?> First<TProjection>(
        IQueryCommand<T, TProjection> command,
        CancellationToken cancellationToken)
        => FirstOrDefaultAsync(command, cancellationToken);

    public async Task<long> Count(
        Expression<Func<T, bool>>? condition,
        CancellationToken cancellationToken)
    {
        await using var db = await DbContextFactory.Create(cancellationToken);
        var query = db.Set<T>().AsQueryable();

        if (condition is not null)
            query = query.Where(condition);

        return await query.LongCountAsync(cancellationToken);
    }

    /// <summary>Shared implementation for <see cref="Single{TProjection}"/> and <see cref="First{TProjection}"/>.</summary>
    private async Task<TProjection?> FirstOrDefaultAsync<TProjection>(
        IQueryCommand<T, TProjection> command,
        CancellationToken cancellationToken)
    {
        await using var db = await DbContextFactory.Create(cancellationToken);
        var query = BuildQuery(db, command);

        return await query
            .Select(command.Projection)
            .FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>
    /// Applies includes, conditions, ordering, skip and take from the command
    /// to produce an <see cref="IQueryable{T}"/> ready for projection.
    /// When a command has <see cref="SplitQueryIncludeThreshold"/> or more includes,
    /// <see cref="RelationalQueryableExtensions.AsSplitQuery"/> is applied to avoid
    /// cartesian explosion across multiple navigation collections.
    /// </summary>
    private static IQueryable<T> BuildQuery<TProjection>(
        BullMonitorDbContext db,
        IQueryCommand<T, TProjection> command)
    {
        IQueryable<T> query = db.Set<T>().AsNoTracking();

        foreach (var include in command.Includes)
            query = query.Include(include);

        if (command.Includes.Count >= SplitQueryIncludeThreshold)
            query = query.AsSplitQuery();

        foreach (var condition in command.Conditions)
            query = query.Where(condition);

        IOrderedQueryable<T>? ordered = null;
        foreach (var (descending, orderExpression) in command.Orders)
        {
            ordered = ordered is null
                ? (descending ? query.OrderByDescending(orderExpression) : query.OrderBy(orderExpression))
                : (descending ? ordered.ThenByDescending(orderExpression) : ordered.ThenBy(orderExpression));
        }

        if (ordered is not null)
            query = ordered;

        if (command.Skip > 0)
            query = query.Skip(command.Skip);

        if (command.Take > 0)
            query = query.Take(command.Take);

        return query;
    }
}
