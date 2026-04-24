using System.Linq.Expressions;

namespace BullMonitor.Common.Extensions.Support;

internal class ParameterRebinder
    : ExpressionVisitor
{
    private Dictionary<ParameterExpression, ParameterExpression> Map { get; }

    internal ParameterRebinder(Dictionary<ParameterExpression, ParameterExpression> map)
    {
        Map = map ?? [];
    }

    internal static Expression ReplaceParameters(Dictionary<ParameterExpression, ParameterExpression> map, Expression exp) =>
        new ParameterRebinder(map).Visit(exp);

    protected override Expression VisitParameter(ParameterExpression node)
    {
        if (Map.TryGetValue(node, out var replacement))
        {
            node = replacement;
        }

        return base.VisitParameter(node);
    }
}
