using System.Linq.Expressions;

namespace BullMonitor.Common.Extensions.Support;

internal class ParameterExpressionToMemberExpressionRebinder
    : ExpressionVisitor
{
    private ParameterExpression ParameterExpression { get; }

    private Expression MemberExpression { get; }

    internal ParameterExpressionToMemberExpressionRebinder(
        ParameterExpression parameterExpression,
        Expression memberExpression)
    {
        ParameterExpression = parameterExpression;
        MemberExpression = memberExpression;
    }

    /// <summary>
    /// Rebind param expression
    /// </summary>
    /// <param name="node"></param>
    /// <returns></returns>
    public override Expression? Visit(Expression? node) =>
        base
            .Visit(
                node == null || node == ParameterExpression
                    ? MemberExpression
                    : node);
}
