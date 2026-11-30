using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using Prism.Constants;
using Prism.Semantic;
using Prism.Semantic.Symbols;

namespace Prism.BoundTree;

internal sealed class BoundSubstitutionRewriter
{
    private readonly AbstractSubstitutionMap _map;

    private BoundSubstitutionRewriter(AbstractSubstitutionMap map)
    {
        _map = map;
    }

    public static BoundExpression Rewrite(BoundExpression node, AbstractSubstitutionMap map)
    {
        return new BoundSubstitutionRewriter(map).VisitExpression(node);
    }

    [return: NotNullIfNotNull(nameof(node))]
    private BoundExpression? VisitExpression(BoundExpression? node)
    {
        // TODO: Expand this. For now we're just visiting the node types that actually produce constant expressions.
        return node switch
        {
            null => null,
            BoundTypeSize x => VisitTypeSize(x),
            BoundUnaryOperation x => VisitUnaryOperation(x),
            BoundBinaryOperation x => VisitBinaryOperation(x),
            BoundConditional x => VisitConditional(x),
            BoundConversion x => VisitConversion(x),
            BoundGenericConstant constant => VisitGenericConstant(constant),
            _ => VisitExpressionFallback(node),
        };
    }

    private BoundTypeSize VisitTypeSize(BoundTypeSize node)
    {
        var newTargetType = _map.SubstituteType(node.TargetType);
        return !ReferenceEquals(node.TargetType, newTargetType) ? node with { TargetType = newTargetType } : node;
    }

    private BoundUnaryOperation VisitUnaryOperation(BoundUnaryOperation node)
    {
        var newOperand = VisitExpression(node.Operand);
        var newType = _map.SubstituteType(node.Type);
        if (ReferenceEquals(node.Operand, newOperand) && ReferenceEquals(node.Type, newType))
            return node;

        return node with
        {
            Type = newType,
            Operand = newOperand,
        };
    }

    private BoundBinaryOperation VisitBinaryOperation(BoundBinaryOperation node)
    {
        var left = VisitExpression(node.Left);
        var right = VisitExpression(node.Right);
        var newType = _map.SubstituteType(node.Type);
        if (
            ReferenceEquals(left, node.Left)
            && ReferenceEquals(right, node.Right)
            && ReferenceEquals(newType, node.Type)
        )
            return node;

        return node with
        {
            Type = newType,
            Left = left,
            Right = right,
        };
    }

    private BoundConditional VisitConditional(BoundConditional conditional)
    {
        var newCondition = VisitExpression(conditional.Condition);
        var newWhenTrue = VisitExpression(conditional.WhenTrue);
        var newWhenFalse = VisitExpression(conditional.WhenFalse);

        if (ReferenceEquals(conditional.Condition, newCondition))
            return conditional;

        Debug.Assert(ReferenceEquals(newWhenTrue.Type, newWhenFalse.Type));

        return conditional with
        {
            Type = newWhenTrue.Type,
            Condition = newCondition,
            WhenTrue = newWhenTrue,
            WhenFalse = newWhenFalse,
        };
    }

    private BoundConversion VisitConversion(BoundConversion node)
    {
        var newOperand = VisitExpression(node.Operand);
        var newType = _map.SubstituteType(node.Type);
        if (ReferenceEquals(node.Operand, newOperand) && ReferenceEquals(node.Type, newType))
            return node;

        return node with
        {
            Operand = newOperand,
            Type = newType,
        };
    }

    private BoundExpression VisitGenericConstant(BoundGenericConstant node)
    {
        var newExpression = _map.SubstituteConstantParameter(node.Parameter);
        return newExpression switch
        {
            ConstantValue value => new BoundLiteral(
                node.SemanticContext,
                node.Syntax,
                _map.SubstituteType(node.Type),
                value
            ),
            BoundExpression expression => expression,
            ConstantParameterSymbol parameter => node with { Parameter = parameter },
            _ => throw new InvalidOperationException("Unexpected unevaluated expression in substitution map"),
        };
    }

    private BoundExpression VisitExpressionFallback(BoundExpression node)
    {
        var newType = _map.SubstituteType(node.Type);
        return !ReferenceEquals(node.Type, newType) ? node with { Type = newType } : node;
    }
}
