using System.Collections.Immutable;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using Prism.BoundTree.Analysis;
using Prism.Constants;
using Prism.Semantic;
using Prism.Semantic.Symbols;
using Prism.Utils;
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

    public static BoundStatement Rewrite(
        BoundStatement node,
        AbstractSubstitutionMap map,
        ISpecializationContext specializationContext
    )
    {
        return new BoundSubstitutionRewriter(map, specializationContext).VisitStatement(node);
    }

    public static FunctionBodyAnalysis Rewrite(
        FunctionBodyAnalysis analysis,
        AbstractSubstitutionMap map,
        ISpecializationContext specializationContext
    )
    {
        return new BoundSubstitutionRewriter(map, specializationContext).VisitFunctionBodyAnalysis(analysis);
    }

    [return: NotNullIfNotNull(nameof(node))]
    public static BoundExpression? Rewrite(
        BoundExpression? node,
        AbstractSubstitutionMap map,
        ISpecializationContext specializationContext
    )
    {
        return new BoundSubstitutionRewriter(map, specializationContext).VisitExpression(node);
    }

    [return: NotNullIfNotNull(nameof(node))]
    private BoundStatement? VisitStatement(BoundStatement? node)
    {
        return node switch
        {
            null => null,
            BoundBlock block => VisitBlock(block),
            BoundVariableDeclaration variableDeclaration => VisitVariableDeclaration(variableDeclaration),
            BoundExpressionStatement expression => VisitExpressionStatement(expression),
            BoundReturnStatement returnStatement => VisitReturnStatement(returnStatement),
            BoundIfStatement ifStatement => VisitIfStatement(ifStatement),
            BoundWhileStatement whileStatement => VisitWhileStatement(whileStatement),
            BoundLoopStatement loopStatement => VisitLoopStatement(loopStatement),
            BoundForStatement forStatement => VisitForStatement(forStatement),
            BoundBreakStatement breakStatement => VisitBreakStatement(breakStatement),
            BoundContinueStatement continueStatement => VisitContinueStatement(continueStatement),
        };
    }

    private BoundBlock VisitBlock(BoundBlock node)
    {
        var newStatements = VisitStatements(node.Statements);
        return node.Update(newStatements);
    }

    private ImmutableArray<BoundStatement> VisitStatements(ImmutableArray<BoundStatement> nodes)
    {
        return VisitNodeGroup(
            nodes,
            this,
            static (@this, s) => @this.VisitStatement(s),
            ReferenceEqualityComparer.Instance
        );
    }

    [return: NotNullIfNotNull(nameof(node))]
    private BoundVariableDeclaration? VisitVariableDeclaration(BoundVariableDeclaration? node)
    {
        if (node is null)
            return null;

        var newVariable = _specializationContext.GetRemappedSymbolOrSelf(node.Variable);
        var newInitializer = VisitExpression(node.Initializer);
        return node.Update(newVariable, newInitializer);
    }

    private BoundExpressionStatement VisitExpressionStatement(BoundExpressionStatement node)
    {
        var newExpression = VisitExpression(node.Expression);
        return node.Update(newExpression);
    }

    private BoundReturnStatement VisitReturnStatement(BoundReturnStatement node)
    {
        var newExpression = VisitExpression(node.Expression);
        return node.Update(newExpression);
    }

    private BoundIfStatement VisitIfStatement(BoundIfStatement node)
    {
        var newCondition = VisitExpression(node.Condition);
        var newThenStatement = VisitStatement(node.ThenStatement);
        var newElseStatement = VisitStatement(node.ElseStatement);
        return node.Update(newCondition, newThenStatement, newElseStatement);
    }

    private BoundWhileStatement VisitWhileStatement(BoundWhileStatement node)
    {
        var newLabel = _specializationContext.GetRemappedSymbolOrSelf(node.Label);
        var newCondition = VisitExpression(node.Condition);
        var newBody = VisitStatement(node.Body);
        return node.Update(newCondition, newBody, newLabel);
    }

    private BoundLoopStatement VisitLoopStatement(BoundLoopStatement node)
    {
        var newLabel = _specializationContext.GetRemappedSymbolOrSelf(node.Label);
        var newBody = VisitStatement(node.Body);
        return node.Update(newBody, newLabel);
    }

    private BoundForStatement VisitForStatement(BoundForStatement node)
    {
        var newLabel = _specializationContext.GetRemappedSymbolOrSelf(node.Label);
        var newVariable = VisitVariableDeclaration(node.Variable);
        var newInitializers = VisitExpressions(node.Initializers);
        var newCondition = VisitExpression(node.Condition);
        var newIncrementors = VisitExpressions(node.Incrementors);
        var newBody = VisitStatement(node.Body);
        return node.Update(newVariable, newInitializers, newCondition, newIncrementors, newBody, newLabel);
    }

    private BoundBreakStatement VisitBreakStatement(BoundBreakStatement node)
    {
        var newLabel = _specializationContext.GetRemappedSymbolOrSelf(node.Label);
        return node.Update(newLabel);
    }

    private BoundContinueStatement VisitContinueStatement(BoundContinueStatement node)
    {
        var newLabel = _specializationContext.GetRemappedSymbolOrSelf(node.Label);
        return node.Update(newLabel);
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
            BoundPropertyAccess x => VisitPropertyAccess(x),
            BoundUnaryOperation x => VisitUnaryOperation(x),
            BoundBinaryOperation x => VisitBinaryOperation(x),
            BoundAssignmentOperation x => VisitAssignment(x),
            BoundConditional x => VisitConditional(x),
            BoundInvocation x => VisitInvocation(x),
            BoundConversion x => VisitConversion(x),
            BoundAddressOf x => VisitAddressOf(x),
            BoundDereference x => VisitDereference(x),
            BoundIndex x => VisitIndex(x),
            BoundCollectionExpression x => VisitCollectionExpression(x),
            BoundNewExpression x => VisitNewExpression(x),
            BoundGenericConstant constant => VisitGenericConstant(constant),
            _ => VisitExpressionFallback(node),
        };
    }

    private BoundTypeSize VisitTypeSize(BoundTypeSize node)
    {
        var newTargetType = _map.SubstituteType(node.TargetType, _specializationContext);
        return node.Update(newTargetType);
    }

    private BoundParameterAccess VisitParameterAccess(BoundParameterAccess access)
    {
        var parameter = _specializationContext.GetRemappedSymbolOrSelf(access.Symbol);
        return access.Update(parameter);
    }

    private BoundPropertyAccess VisitPropertyAccess(BoundPropertyAccess access)
    {
        var newOwner = VisitExpression(access.Owner);
        var accessThroughType = access.AccessThroughType is not null
            ? _map.SubstituteType(access.AccessThroughType, _specializationContext)
            : null;
        var property = accessThroughType is not null
            ? LookupMatchingMember(accessThroughType, accessThroughType, access.Symbol)
            : access.Symbol;
        var selectedGetter = access.SelectedGetter is not null
            ? _specializationContext.GetRemappedSymbolOrSelf(access.SelectedGetter)
            : null;
        var selectedSetter = access.SelectedSetter is not null
            ? _specializationContext.GetRemappedSymbolOrSelf(access.SelectedSetter)
            : null;

        return access.Update(newOwner, property, accessThroughType, selectedGetter, selectedSetter);
    }

    private BoundVariableAccess VisitVariableAccess(BoundVariableAccess access)
    {
        var newOwner = VisitExpression(access.Owner);
        var newVariable = newOwner is not null
            ? LookupMatchingMember(newOwner.Type, access.Owner!.Type, access.Symbol)
            : _specializationContext.GetRemappedSymbolOrSelf(access.Symbol);

        return access.Update(newOwner, newVariable);
    }

    private BoundUnaryOperation VisitUnaryOperation(BoundUnaryOperation node)
    {
        var newOperand = VisitExpression(node.Operand);
        var newType = _map.SubstituteType(node.Type, _specializationContext);
        return node.Update(newType, newOperand, node.Operation);
    }

    private BoundBinaryOperation VisitBinaryOperation(BoundBinaryOperation node)
    {
        var left = VisitExpression(node.Left);
        var right = VisitExpression(node.Right);
        var newType = _map.SubstituteType(node.Type, _specializationContext);
        return node.Update(newType, left, right, node.Operation);
    }

    private BoundAssignmentOperation VisitAssignment(BoundAssignmentOperation node)
    {
        var left = VisitExpression(node.Left);
        var right = VisitExpression(node.Right);
        return node.Update(left, right, node.Operation);
    }

    private BoundInvocation VisitInvocation(BoundInvocation invocation)
    {
        var receiver = VisitExpression(invocation.Receiver);
        var accessThroughType = invocation.AccessThroughType is not null
            ? _map.SubstituteType(invocation.AccessThroughType, _specializationContext)
            : null;
        var function = accessThroughType is not null
            ? LookupMatchingMember(accessThroughType, invocation.AccessThroughType!, invocation.Function)
            : _specializationContext.GetRemappedSymbolOrSelf(invocation.Function);

        if (function.IsGeneric)
        {
            var newGenericArgs = function
                .GenericArguments.Select(x => _map.SubstituteGenericArgument(x, _specializationContext))
                .ToImmutableArray();
            function = function.ConstructedFrom.Construct(newGenericArgs);
        }

        var arguments = VisitExpressions(invocation.Arguments);

        return invocation.Update(function, accessThroughType, receiver, arguments);
    }

    private ImmutableArray<BoundExpression> VisitExpressions(ImmutableArray<BoundExpression> expressions)
    {
        return VisitNodeGroup(
            expressions,
            this,
            static (r, e) => r.VisitExpression(e),
            ReferenceEqualityComparer.Instance
        );
    }

    private static ImmutableArray<T> VisitNodeGroup<T, TContext>(
        ImmutableArray<T> items,
        TContext context,
        Func<TContext, T, T> visit,
        IEqualityComparer<T>? equalityComparer = null
    )
    {
        if (items.IsEmpty)
            return items;

        equalityComparer ??= EqualityComparer<T>.Default;
        T[]? newItems = null;
        foreach (var (i, oldItems) in items.AsValueEnumerable().Index())
        {
            var newItem = visit(context, oldItems);
            if (equalityComparer.Equals(oldItems, newItem))
            {
                newItems?[i] = newItem;
            }
            else
            {
                newItems ??= [.. items];
                newItems[i] = newItem;
            }
        }

        return newItems is not null ? ImmutableCollectionsMarshal.AsImmutableArray(newItems) : items;
    }

    private BoundConditional VisitConditional(BoundConditional conditional)
    {
        var newCondition = VisitExpression(conditional.Condition);
        var newWhenTrue = VisitExpression(conditional.WhenTrue);
        var newWhenFalse = VisitExpression(conditional.WhenFalse);

        Debug.Assert(ReferenceEquals(newWhenTrue.Type, newWhenFalse.Type));

        return conditional.Update(newWhenTrue.Type, newCondition, newWhenTrue, newWhenFalse);
    }

    private BoundConversion VisitConversion(BoundConversion node)
    {
        var newOperand = VisitExpression(node.Operand);
        var newType = _map.SubstituteType(node.Type, _specializationContext);

        return node.Update(newType, newOperand, node.Conversion);
    }

    private BoundAddressOf VisitAddressOf(BoundAddressOf node)
    {
        var newOperand = VisitExpression(node.Operand);
        var newType = _map.SubstituteType(node.Type, _specializationContext);
        return node.Update(newOperand, newType, node.IsMutable);
    }

    private BoundDereference VisitDereference(BoundDereference node)
    {
        var newOperand = VisitExpression(node.Operand);
        var newType = _map.SubstituteType(node.Type, _specializationContext);
        return node.Update(newOperand, newType, node.IsAssignable);
    }

    private BoundIndex VisitIndex(BoundIndex node)
    {
        var newOperand = VisitExpression(node.Operand);
        var newIndex = VisitExpression(node.Index);
        var newType = _map.SubstituteType(node.Type, _specializationContext);
        return node.Update(newOperand, newIndex, newType);
    }

    private BoundCollectionExpression VisitCollectionExpression(BoundCollectionExpression node)
    {
        var newExpressions = VisitExpressions(node.Expressions);
        var newType = _map.SubstituteType(node.Type, _specializationContext);
        return node.Update(newType, newExpressions);
    }

    private BoundNewExpression VisitNewExpression(BoundNewExpression node)
    {
        var newType = _map.SubstituteType(node.Type, _specializationContext);
        var newConstructor = LookupMatchingMember(newType, node.Type, node.Constructor);
        var newArguments = VisitExpressions(node.Arguments);
        var newInitializers = VisitFieldInitializers(newType, node.Initializers);
        return node.Update(newType, newConstructor, newArguments, newInitializers);
    }

    private ImmutableArray<BoundFieldInitializer> VisitFieldInitializers(
        TypeSymbol newType,
        ImmutableArray<BoundFieldInitializer> fieldInitializers
    )
    {
        return VisitNodeGroup(fieldInitializers, (This: this, Type: newType), static (t, f) =>
            t.This.VisitFieldInitializer(t.Type, f)
        );
    }

    private BoundFieldInitializer VisitFieldInitializer(TypeSymbol newType, BoundFieldInitializer node)
    {
        var newField = LookupMatchingMember(newType, node.Field.ContainingType!, node.Field);
        var newValue = VisitExpression(node.Value);
        return new BoundFieldInitializer(newField, newValue);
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
            ConstantParameterSymbol parameter => node.Update(parameter),
            _ => throw new InvalidOperationException("Unexpected unevaluated expression in substitution map"),
        };
    }

    private BoundExpression VisitExpressionFallback(BoundExpression node)
    {
        Debug.Assert(
            node is not BoundSpeculativeExpression,
            "Speculative expressions should not live long enough to get here"
        );
        Debug.Assert(node.IsTerminal, "Non-terminal expression using the default rewrite implementation.");
        var newType = _map.SubstituteType(node.Type, _specializationContext);
        return node.WithType(newType);
    }

    private static TSymbol LookupMatchingMember<TSymbol>(TypeSymbol type, TypeSymbol accessedThrough, TSymbol symbol)
        where TSymbol : Symbol
    {
        // TODO: We may want to shift this to the context or apply some other kind of caching, but for now this will do.

        var containingType = symbol.ContainingType;
        Debug.Assert(containingType is not null);

        if (containingType == type)
            return symbol;

        if (
            accessedThrough is TypeParameterSymbol
            && containingType.Kind is NamedTypeKind.Interface or NamedTypeKind.Concept
        )
        {
            return type.FindImplementingMember(symbol).RequireNonNull();
        }

        return type.GetMembers(symbol.Name)
            .OfType<TSymbol>()
            .Single(m => m.ContainingType?.OriginalDefinition == containingType.OriginalDefinition);
    }

    private FunctionBodyAnalysis VisitFunctionBodyAnalysis(FunctionBodyAnalysis analysis)
    {
        var newSymbols = VisitSymbolSet(analysis.AddressTakenSymbols);
        return newSymbols != analysis.AddressTakenSymbols ? new FunctionBodyAnalysis(newSymbols) : analysis;
    }

    private ImmutableHashSet<TSymbol> VisitSymbolSet<TSymbol>(ImmutableHashSet<TSymbol> symbols)
        where TSymbol : Symbol
    {
        ImmutableHashSet<TSymbol>.Builder? builder = null;
        foreach (var symbol in symbols)
        {
            var newSymbol = _specializationContext.GetRemappedSymbolOrSelf(symbol);
            if (ReferenceEquals(newSymbol, symbol))
                continue;

            builder ??= symbols.ToBuilder();
            builder.Remove(symbol);
            builder.Add(newSymbol);
        }

        return builder?.ToImmutable() ?? symbols;
    }
}
