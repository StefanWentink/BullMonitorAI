using System.Linq.Expressions;

namespace BullMonitor.Common.Extensions.Support;

internal class ReplaceExpressionVisitor
    : ExpressionVisitor
{
    private Expression OriginalExpression { get; }

    private Expression ReplacementExpression { get; }

    internal ReplaceExpressionVisitor(Expression originalExpression, Expression replacementExpression)
    {
        OriginalExpression = originalExpression;
        ReplacementExpression = replacementExpression;
    }

    public override Expression? Visit(Expression? node) =>
        node == OriginalExpression
            ? ReplacementExpression
            : base.Visit(node);
}
