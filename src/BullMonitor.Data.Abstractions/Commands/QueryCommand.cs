using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using BullMonitor.Data.Abstractions.Interfaces;

namespace BullMonitor.Data.Abstractions.Commands;

public record QueryCommand<T>
    : QueryCommand<T, T>
    , IQueryCommand<T>
    where T : class
{
    [SetsRequiredMembers]
    public QueryCommand()
    {
        Projection = x => x;
    }
}

/// <summary>
/// Base record providing WHERE conditions and paging shared by all query command types.
/// </summary>
public abstract record QueryCommandBase<T>
    : IQueryCommandBase<T>
    where T : class
{
    public int Take { get; init; }

    public int Skip { get; init; }

    public List<Expression<Func<T, bool>>> Conditions { get; } = [];

    public void AddCondition(Expression<Func<T, bool>> conditionExpression)
        => Conditions.Add(conditionExpression);
}

public record QueryCommand<T, TProjection>
    : QueryCommandBase<T>
    , IQueryCommand<T, TProjection>
    where T : class
{
    public required Expression<Func<T, TProjection>> Projection { get; init; }

    public List<(bool descending, Expression<Func<T, object>> orderExpression)> Orders { get; } = [];

    public List<Expression<Func<T, object>>> Includes { get; } = [];

    public void AddIncludes(Expression<Func<T, object>> includeExpression)
        => Includes.Add(includeExpression);

    public void AddOrder(bool descending, Expression<Func<T, object>> orderExpression)
        => Orders.Add((descending, orderExpression));
}

/// <summary>
/// Query command that groups rows by a key and projects each group into a result.
/// Inherits WHERE conditions and paging from <see cref="QueryCommandBase{T}"/>.
/// Orders apply to the projected result (post-aggregation).
/// </summary>
public record GroupedQueryCommand<T, TKey, TProjection>
    : QueryCommandBase<T>
    , IGroupedQueryCommand<T, TKey, TProjection>
    where T : class
{
    public required Expression<Func<T, TKey>> GroupBy { get; init; }

    public required Expression<Func<IGrouping<TKey, T>, TProjection>> Projection { get; init; }

    public List<(bool descending, Expression<Func<TProjection, object>> orderExpression)> Orders { get; } = [];

    public void AddOrder(bool descending, Expression<Func<TProjection, object>> orderExpression)
        => Orders.Add((descending, orderExpression));
}
