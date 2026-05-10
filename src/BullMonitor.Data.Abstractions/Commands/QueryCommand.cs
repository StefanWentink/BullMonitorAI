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

public record QueryCommand<T, TProjection>
    : IQueryCommand<T, TProjection>
    where T : class
{
    public int Take { get; init; }

    public int Skip { get; init; }

    public List<Expression<Func<T, bool>>> Conditions { get; } = [];

    public required Expression<Func<T, TProjection>> Projection { get; init; }

    public List<(bool descending, Expression<Func<T, object>> orderExpression)> Orders { get; } = [];

    public List<Expression<Func<T, object>>> Includes { get; } = [];

    public IQueryCommand<T, TProjection> AddCondition(Expression<Func<T, bool>> conditionExpression)
    {
        Conditions.Add(conditionExpression);
        return this;
    }
    public IQueryCommand<T, TProjection> AddIncludes(Expression<Func<T, object>> includeExpression)
    {
        Includes.Add(includeExpression);
        return this;
    }

    public IQueryCommand<T, TProjection> AddOrder(bool descending, Expression<Func<T, object>> orderExpression)
    {
        Orders.Add((descending, orderExpression));
        return this;
    }
}
