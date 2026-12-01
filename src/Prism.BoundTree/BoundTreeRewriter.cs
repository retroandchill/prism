using System.Collections.Immutable;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using Prism.Constants;
using Prism.Semantic;
using Prism.Semantic.Symbols;
using ZLinq;

namespace Prism.BoundTree;

internal sealed class BoundSubstitutionRewriter
{
    private readonly AbstractSubstitutionMap _map;
    private readonly ISpecializationContext _specializationContext;

    private BoundSubstitutionRewriter(AbstractSubstitutionMap map, ISpecializationContext specializationContext)
    {
        _map = map;
        _specializationContext = specializationContext;
    }

    public static BoundExpression Rewrite(
        BoundExpression node,
        AbstractSubstitutionMap map,
        ISpecializationContext specializationContext
    )
    {
        return new BoundSubstitutionRewriter(map, specializationContext).VisitExpression(node);
    }

    [return: NotNullIfNotNull(nameof(node))]
    private BoundExpression? VisitExpression(BoundExpression? node)
    {
        // TODO: Expand this. For now we're just visiting the node types that actually produce constant expressions.
        return node switch
        {
            null => null,
            BoundTypeSize x => VisitTypeSize(x),
            BoundVariableAccess x => VisitVariableAccess(x),
            BoundParameterAccess x => VisitParameterAccess(x),
            BoundUnaryOperation x => VisitUnaryOperation(x),
            BoundBinaryOperation x => VisitBinaryOperation(x),
            BoundAssignmentOperation x => VisitAssignment(x),
            BoundConditional x => VisitConditional(x),
            BoundInvocation x => VisitInvocation(x),
            BoundConversion x => VisitConversion(x),
            BoundGenericConstant constant => VisitGenericConstant(constant),
            _ => VisitExpressionFallback(node),
        };
    }

    private BoundTypeSize VisitTypeSize(BoundTypeSize node)
    {
        var newTargetType = _map.SubstituteType(node.TargetType, _specializationContext);
        return !ReferenceEquals(node.TargetType, newTargetType) ? node with { TargetType = newTargetType } : node;
    }

    private BoundParameterAccess VisitParameterAccess(BoundParameterAccess access)
    {
        var parameter = _specializationContext.GetRemappedSymbolOrSelf(access.Symbol);
        if (ReferenceEquals(access.Symbol, parameter))
            return access;

        return access with
        {
            Symbol = parameter,
        };
    }

    private BoundVariableAccess VisitVariableAccess(BoundVariableAccess access)
    {
        var newOwner = VisitExpression(access.Owner);
        var newVariable = newOwner is not null
            ? LookupMatchingMember(newOwner.Type, access.Symbol)
            : _specializationContext.GetRemappedSymbolOrSelf(access.Symbol);

        if (ReferenceEquals(access.Symbol, newVariable) && ReferenceEquals(access.Owner, newOwner))
            return access;

        return access with
        {
            Symbol = newVariable,
            Owner = newOwner,
        };
    }

    private BoundUnaryOperation VisitUnaryOperation(BoundUnaryOperation node)
    {
        var newOperand = VisitExpression(node.Operand);
        var newType = _map.SubstituteType(node.Type, _specializationContext);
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
        var newType = _map.SubstituteType(node.Type, _specializationContext);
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

    private BoundAssignmentOperation VisitAssignment(BoundAssignmentOperation node)
    {
        var left = VisitExpression(node.Left);
        var right = VisitExpression(node.Right);
        if (ReferenceEquals(left, node.Left) && ReferenceEquals(right, node.Right))
            return node;

        return node with
        {
            Left = left,
            Right = right,
        };
    }

    private BoundInvocation VisitInvocation(BoundInvocation invocation)
    {
        var receiver = VisitExpression(invocation.Receiver);
        var function = receiver is not null
            ? LookupMatchingMember(StripOffReferencesFromReceiver(receiver.Type), invocation.Function)
            : _specializationContext.GetRemappedSymbolOrSelf(invocation.Function);

        if (function.IsGeneric)
        {
            var newGenericArgs = function
                .GenericArguments.Select(x => _map.SubstituteGenericArgument(x, _specializationContext))
                .ToImmutableArray();
            function = function.ConstructedFrom.Construct(newGenericArgs);
        }

        var arguments = VisitExpressions(invocation.Arguments);

        if (
            ReferenceEquals(receiver, invocation.Receiver)
            && ReferenceEquals(function, invocation.Function)
            && arguments == invocation.Arguments
        )
        {
            return invocation;
        }

        return invocation with
        {
            Receiver = receiver,
            Function = function,
            Arguments = arguments,
        };

        static TypeSymbol StripOffReferencesFromReceiver(TypeSymbol type)
        {
            while (type is ReferenceTypeSymbol referenceType)
            {
                type = referenceType.ReferencedType;
            }

            return type;
        }
    }

    private ImmutableArray<BoundExpression> VisitExpressions(ImmutableArray<BoundExpression> expressions)
    {
        BoundExpression[]? newExpressions = null;
        foreach (var (i, oldExpression) in expressions.AsValueEnumerable().Index())
        {
            var newExpression = VisitExpression(oldExpression);
            if (ReferenceEquals(oldExpression, newExpression))
            {
                newExpressions?[i] = newExpression;
            }
            else
            {
                newExpressions ??= [.. expressions];
                newExpressions[i] = newExpression;
            }
        }

        return newExpressions is not null ? ImmutableCollectionsMarshal.AsImmutableArray(newExpressions) : expressions;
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
        var newType = _map.SubstituteType(node.Type, _specializationContext);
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
                _map.SubstituteType(node.Type, _specializationContext),
                value
            ),
            BoundExpression expression => expression,
            ConstantParameterSymbol parameter => node with { Parameter = parameter },
            _ => throw new InvalidOperationException("Unexpected unevaluated expression in substitution map"),
        };
    }

    private BoundExpression VisitExpressionFallback(BoundExpression node)
    {
        var newType = _map.SubstituteType(node.Type, _specializationContext);
        return !ReferenceEquals(node.Type, newType) ? node with { Type = newType } : node;
    }

    private static TSymbol LookupMatchingMember<TSymbol>(TypeSymbol type, TSymbol symbol)
        where TSymbol : Symbol
    {
        // TODO: We may want to shift this to the context or apply some other kind of caching, but for now this will do.

        var containingType = symbol.ContainingType;
        Debug.Assert(containingType is not null);
        return containingType == type
            ? symbol
            : type.GetMembers(symbol.Name)
                .OfType<TSymbol>()
                .Single(m => m.ContainingType?.OriginalDefinition == containingType.OriginalDefinition);
    }
}
