using System.Linq.Expressions;
using BullMonitor.Common.Extensions.Support;

namespace BullMonitor.Common.Extensions;


public static class ExpressionExtensions
{
    /// <summary>
    /// Applies a type based <see cref="propertySelector"/> and <see cref="propertyPredicate"/> to a single expression.
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <typeparam name="TSelector"></typeparam>
    /// <param name="propertySelector"></param>
    /// <param name="propertyPredicate"></param>
    /// <returns></returns>
    /// <exception cref="ArgumentException">When <paramref name="propertySelector"/> not <see cref="MemberExpression"/>.</exception>
    public static Expression<Func<T, TResult>> CombineSelectorParamExpression<T, TSelector, TResult>(
        this Expression<Func<T, TSelector>> propertySelector,
        Expression<Func<TSelector, TResult>> propertyPredicate)
    {
        ArgumentNullException.ThrowIfNull(propertySelector);

        if (propertySelector.Body is not MemberExpression memberExpression)
        {
            throw new ArgumentException(
                $"{nameof(propertySelector)} is not a {typeof(MemberExpression).Name}.",
                nameof(propertySelector));
        }

        var rebinder = new ParameterExpressionToMemberExpressionRebinder(propertyPredicate.Parameters[0], memberExpression);
        var expression = Expression.Lambda<Func<T, TResult>>(propertyPredicate.Body, propertySelector.Parameters);

        return (Expression<Func<T, TResult>>)rebinder.Visit(expression);
    }

    /// <summary>
    /// Combine an expression collection with the <see cref="And{T}"/> operator.
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <param name="expressions"></param>
    /// <returns></returns>
    public static Expression<Func<T, bool>>? And<T>(
        this ICollection<Expression<Func<T, bool>>>? expressions)
    {
        if (expressions is null)
        {
            return null;
        }

        return expressions.Count switch
        {
            0 => null,
            1 => expressions.Single(),
            _ => expressions.Aggregate((x, y) => x.And(y)),
        };
    }

    /// <summary>
    /// Combine two expressions.
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <param name="expression"></param>
    /// <param name="additionalExpression"></param>
    /// <returns></returns>
    public static Expression<Func<T, bool>> And<T>(
        this Expression<Func<T, bool>>? expression,
        Expression<Func<T, bool>> additionalExpression) =>
        expression
            .Combine(additionalExpression, false);

    /// <summary>
    /// Combine an expression collection with the <see cref="Or{T}"/> operator.
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <param name="expressions"></param>
    /// <returns></returns>
    public static Expression<Func<T, bool>>? Or<T>(
        this ICollection<Expression<Func<T, bool>>> expressions)
    {
        if (expressions is null)
        {
            return null;
        }

        return expressions.Count switch
        {
            0 => null,
            1 => expressions.Single(),
            _ => expressions.Aggregate((x, y) => x.Or(y)),
        };
    }

    /// <summary>
    /// Combine two expressions.
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <param name="expression"></param>
    /// <param name="additionalExpression"></param>
    /// <returns></returns>
    public static Expression<Func<T, bool>> Or<T>(
        this Expression<Func<T, bool>> expression,
        Expression<Func<T, bool>> additionalExpression)
    {
        return expression
            .Combine(additionalExpression, true);
    }

    private static Expression<Func<T, bool>> Combine<T>(
        this Expression<Func<T, bool>>? expression,
        Expression<Func<T, bool>> additionalExpression, bool or)
    {
        if (expression == default)
        {
            return additionalExpression;
        }

        if (additionalExpression == default)
        {
            return expression;
        }

        return or
            ? expression.ComposeOr(additionalExpression)
            : expression.ComposeAnd(additionalExpression);
    }

    /// <summary>
    /// Combine two expressions.
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <typeparam name="TResult"></typeparam>
    /// <param name="expression"></param>
    /// <param name="additionalExpression"></param>
    /// <returns></returns>
    public static Expression<Func<TResult, bool>> AndSub<T, TResult>(
        this Expression<Func<T, bool>> expression,
        Expression<Func<TResult, bool>> additionalExpression)
        where TResult : T
    {
        return expression.CombineSub(additionalExpression, false);
    }

    /// <summary>
    /// Combine two expressions.
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <typeparam name="TResult"></typeparam>
    /// <param name="expression"></param>
    /// <param name="additionalExpression"></param>
    /// <returns></returns>
    public static Expression<Func<TResult, bool>> OrSub<T, TResult>(
        this Expression<Func<T, bool>> expression,
        Expression<Func<TResult, bool>> additionalExpression)
        where TResult : T
    {
        return expression.CombineSub(additionalExpression, true);
    }

    private static Expression<Func<TResult, bool>> CombineSub<T, TResult>(
        this Expression<Func<T, bool>> expression,
        Expression<Func<TResult, bool>> additionalExpression,
        bool or)
        where TResult : T
    {
        if (expression == default)
        {
            return additionalExpression;
        }

        return or
            ? expression.ComposeOrSub(additionalExpression)
            : expression.ComposeAndSub(additionalExpression);
    }

    private static Expression<Func<T, bool>> ComposeAnd<T>(this Expression<Func<T, bool>> first, Expression<Func<T, bool>> second)
    {
        return first.Compose(second, Expression.AndAlso);
    }

    private static Expression<Func<TResult, bool>> ComposeAndSub<T, TResult>(this Expression<Func<T, bool>> first, Expression<Func<TResult, bool>> second)
        where
        TResult : T
    {
        return ComposeSub(first, second, true);
    }

    private static Expression<Func<T, bool>> ComposeOr<T>(this Expression<Func<T, bool>> first, Expression<Func<T, bool>> second)
    {
        return first.Compose(second, Expression.OrElse);
    }

    private static Expression<Func<TResult, bool>> ComposeOrSub<T, TResult>(this Expression<Func<T, bool>> first, Expression<Func<TResult, bool>> second)
        where TResult : T
    {
        return first.ComposeSub(second, false);
    }

    private static Expression<T> Compose<T>(this Expression<T> first, Expression<T> second, Func<Expression, Expression, Expression> merge)
    {
        // build parameter map (from parameters of second to parameters of first)
        var map = first.Parameters.Select((f, i) => new { f, s = second.Parameters[i] }).ToDictionary(p => p.s, p => p.f);

        // replace parameters in the second lambda expression with parameters from the first
        var secondBody = ParameterRebinder.ReplaceParameters(map, second.Body);

        // apply composition of lambda expression bodies to parameters from the first expression
        return Expression.Lambda<T>(merge(first.Body, secondBody), first.Parameters);
    }

    private static Expression<Func<TResult, bool>> ComposeSub<T, TResult>(
        this Expression<Func<T, bool>> expression,
        Expression<Func<TResult, bool>> additionalExpression,
        bool and)
        where TResult : T
    {
        var parameter = Expression.Parameter(typeof(TResult));

        var leftVisitor = new ReplaceExpressionVisitor(expression.Parameters[0], parameter);
        var left = leftVisitor.Visit(expression.Body);

        var secondaryExpression = additionalExpression;
        var expressionOperatorAnd = and;

        if (secondaryExpression == default)
        {
            secondaryExpression = _ => true;
            expressionOperatorAnd = true;
        }

        var rightVisitor = new ReplaceExpressionVisitor(secondaryExpression.Parameters[0], parameter);
        var right = rightVisitor.Visit(secondaryExpression.Body);

        if (left == default)
        {
            return secondaryExpression;
        }
        if (right == default)
        {
            return secondaryExpression;
        }

        return Expression
            .Lambda<Func<TResult, bool>>(
            expressionOperatorAnd
                ? Expression.AndAlso(left, right)
                : Expression.OrElse(left, right),
            parameter);
    }

    /// <summary>
    /// Gets the negation of a generic expression
    /// </summary>
    /// <typeparam name="T">The type of the expression</typeparam>
    /// <param name="expression">The expression to negate</param>
    /// <returns>The negated expression</returns>
    public static Expression<T> Not<T>(this Expression<T> expression)
    {
        ArgumentNullException.ThrowIfNull(expression);
        return Expression.Lambda<T>(
            Expression.Not(expression.Body),
            expression.Parameters);
    }

    /// <summary>
    /// Either creates a conjunction between the current expression and the new expression, or returns the new expression if current expression is null
    /// </summary>
    /// <typeparam name="T">The type mapped to a boolean</typeparam>
    /// <param name="currentExpression">Nullable expression that is build up</param>
    /// <param name="newExpression">Expression to add to the current</param>
    /// <returns></returns>
    public static Expression<Func<T, bool>> AndOrCreate<T>(
        this Expression<Func<T, bool>>? currentExpression,
        Expression<Func<T, bool>> newExpression) =>
        currentExpression == null
            ? newExpression
            : currentExpression.And(newExpression);
}

