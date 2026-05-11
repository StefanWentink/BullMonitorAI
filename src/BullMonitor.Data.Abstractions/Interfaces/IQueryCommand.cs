using System.Linq.Expressions;

namespace BullMonitor.Data.Abstractions.Interfaces;

/// <summary>
/// Base interface for all query commands. Provides WHERE conditions and paging (Skip/Take).
/// Extended by <see cref="IQueryCommand{T, TProjection}"/> for row queries
/// and <see cref="IGroupedQueryCommand{T, TKey, TProjection}"/> for GROUP BY queries.
/// </summary>
public interface IQueryCommandBase<T>
    where T : class
{
    int Take { get; init; }

    int Skip { get; init; }

    List<Expression<Func<T, bool>>> Conditions { get; }

    void AddCondition(Expression<Func<T, bool>> conditionExpression);
}

public interface IQueryCommand<T>
    : IQueryCommand<T, T>
    where T : class;

public interface IQueryCommand<T, TProjection>
    : IQueryCommandBase<T>
    where T : class
{
    Expression<Func<T, TProjection>> Projection { get; init; }

    List<(bool descending, Expression<Func<T, object>> orderExpression)> Orders { get; }

    List<Expression<Func<T, object>>> Includes { get; }

    void AddIncludes(Expression<Func<T, object>> includeExpression);

    void AddOrder(bool descending, Expression<Func<T, object>> orderExpression);
}

/// <summary>
/// Query command that groups rows by a key and projects each group into a result.
/// Used for aggregations (MAX, COUNT, etc.) that translate to SQL GROUP BY.
/// Shares <see cref="IQueryCommandBase{T}.Conditions"/> (WHERE), Skip and Take with row queries.
/// Orders apply to the <typeparamref name="TProjection"/> (post-aggregation), not to <typeparamref name="T"/>.
/// </summary>
public interface IGroupedQueryCommand<T, TKey, TProjection>
    : IQueryCommandBase<T>
    where T : class
{
    Expression<Func<T, TKey>> GroupBy { get; init; }

    Expression<Func<IGrouping<TKey, T>, TProjection>> Projection { get; init; }

    List<(bool descending, Expression<Func<TProjection, object>> orderExpression)> Orders { get; }

    void AddOrder(bool descending, Expression<Func<TProjection, object>> orderExpression);
}
