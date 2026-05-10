using System.Linq.Expressions;

namespace BullMonitor.Data.Abstractions.Interfaces;

public interface IQueryCommand<T>
    : IQueryCommand<T, T>;

public interface IQueryCommand<T, TProjection>
{
    int Take { get; init; }

    int Skip { get; init; }

    List<Expression<Func<T, bool>>> Conditions { get; }

    Expression<Func<T, TProjection>> Projection { get; init; }

    List<(bool descending, Expression<Func<T, object>> orderExpression)> Orders { get; }

    List<Expression<Func<T, object>>> Includes { get; }

    IQueryCommand<T, TProjection> AddCondition(Expression<Func<T, bool>> conditionExpression);

    IQueryCommand<T, TProjection> AddIncludes(Expression<Func<T, object>> includeExpression);

    IQueryCommand<T, TProjection> AddOrder(bool descending, Expression<Func<T, object>> orderExpression);
}
