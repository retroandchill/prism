using System.Collections.Immutable;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using Prism.FlowAnalysis;
using Prism.Semantic;
using Prism.Symbols;
using Prism.Utils;
using ZLinq;
using ConstantValue = Prism.Semantic.Constants.ConstantValue;

namespace Prism.BoundTree;

internal sealed class BoundSubstitutionRewriter : BoundTreeRewriter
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
        return new BoundSubstitutionRewriter(map, specializationContext).Visit(node);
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
        return new BoundSubstitutionRewriter(map, specializationContext).Visit(node);
    }

    protected override BoundPropertyAccess VisitPropertyAccess(BoundPropertyAccess access)
    {
        var newOwner = Visit(access.Owner);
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

    protected override BoundVariableAccess VisitVariableAccess(BoundVariableAccess access)
    {
        var newOwner = Visit(access.Owner);
        var newVariable = newOwner is not null
            ? LookupMatchingMember(newOwner.Type, access.Owner!.Type, access.Symbol)
            : _specializationContext.GetRemappedSymbolOrSelf(access.Symbol);

        return access.Update(newOwner, newVariable);
    }

    protected override BoundInvocation VisitInvocation(BoundInvocation invocation)
    {
        var receiver = Visit(invocation.Receiver);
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

        var arguments = VisitList(invocation.Arguments);

        return invocation.Update(function, accessThroughType, receiver, arguments);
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

    protected override BoundNewExpression VisitNewExpression(BoundNewExpression node)
    {
        var newType = _map.SubstituteType(node.Type, _specializationContext);
        var newConstructor = LookupMatchingMember(newType, node.Type, node.Constructor);
        var newArguments = VisitList(node.Arguments);
        var newInitializers = VisitFieldInitializers(newType, node.Initializers);
        return node.Update(newType, newConstructor, newArguments, newInitializers);
    }

    private ImmutableArray<BoundExpression> VisitFieldInitializers(
        TypeSymbol newType,
        ImmutableArray<BoundExpression> fieldInitializers
    )
    {
        return VisitNodeGroup(fieldInitializers, (This: this, Type: newType), static (t, f) =>
            t.This.VisitFieldInitializer(t.Type, f)
        );
    }

    private BoundExpression VisitFieldInitializer(TypeSymbol newType, BoundExpression node)
    {
        if (node is not BoundAssignmentOperation assignment)
        {
            return Visit(node);
        }

        switch (assignment.Left)
        {
            case BoundVariableAccess access:
            {
                var newField = LookupMatchingMember(newType, access.Symbol.ContainingType!, access.Symbol);
                var newAccess = access.Update(access.Owner, newField);
                var newValue = Visit(assignment.Right);
                return assignment.Update(newAccess, newValue, assignment.Operation);
            }
            case BoundPropertyAccess access:
            {
                var newField = LookupMatchingMember(newType, access.Symbol.ContainingType!, access.Symbol);
                var selectedGetter = access.SelectedGetter is not null
                    ? _specializationContext.GetRemappedSymbolOrSelf(access.SelectedGetter)
                    : null;
                var selectedSetter = access.SelectedSetter is not null
                    ? _specializationContext.GetRemappedSymbolOrSelf(access.SelectedSetter)
                    : null;
                var newAccess = access.Update(access.Owner, newField, newType, selectedGetter, selectedSetter);
                var newValue = Visit(assignment.Right);
                return assignment.Update(newAccess, newValue, assignment.Operation);
            }
            default:
                return Visit(node);
        }
    }

    protected override BoundExpression VisitGenericConstant(BoundGenericConstant node)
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

    protected override VariableSymbol? VisitVariableSymbol(VariableSymbol? variable)
    {
        return _specializationContext.GetRemappedSymbolOrSelf(variable);
    }

    protected override ParameterSymbol? VisitParameterSymbol(ParameterSymbol? parameter)
    {
        return _specializationContext.GetRemappedSymbolOrSelf(parameter);
    }

    protected override PropertySymbol? VisitPropertySymbol(PropertySymbol? property)
    {
        return _specializationContext.GetRemappedSymbolOrSelf(property);
    }

    protected override FunctionSymbol? VisitFunctionSymbol(FunctionSymbol? function)
    {
        return _specializationContext.GetRemappedSymbolOrSelf(function);
    }

    protected override TypeSymbol? VisitTypeSymbol(TypeSymbol? type)
    {
        return _specializationContext.GetRemappedSymbolOrSelf(type);
    }

    protected override LabelSymbol? VisitLabelSymbol(LabelSymbol? label)
    {
        return _specializationContext.GetRemappedSymbolOrSelf(label);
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
