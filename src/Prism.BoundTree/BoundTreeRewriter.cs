// @file BoundTreeRewriter.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using Prism.Semantic.Symbols;
using ZLinq;

namespace Prism.BoundTree;

internal abstract partial class BoundTreeRewriter
{
    protected virtual FieldOrPropertySymbol VisitVariableOrPropertySymbol(FieldOrPropertySymbol field)
    {
        return field switch
        {
            VariableSymbol variableSymbol => VisitVariableSymbol(variableSymbol),
            PropertySymbol propertySymbol => VisitPropertySymbol(propertySymbol),
        };
    }

    [return: NotNullIfNotNull(nameof(variable))]
    protected virtual VariableSymbol? VisitVariableSymbol(VariableSymbol? variable)
    {
        return variable;
    }

    [return: NotNullIfNotNull(nameof(parameter))]
    protected virtual ParameterSymbol? VisitParameterSymbol(ParameterSymbol? parameter)
    {
        return parameter;
    }

    [return: NotNullIfNotNull(nameof(property))]
    protected virtual PropertySymbol? VisitPropertySymbol(PropertySymbol? property)
    {
        return property;
    }

    [return: NotNullIfNotNull(nameof(function))]
    protected virtual FunctionSymbol? VisitFunctionSymbol(FunctionSymbol? function)
    {
        return function;
    }

    [return: NotNullIfNotNull(nameof(type))]
    protected virtual TypeSymbol? VisitTypeSymbol(TypeSymbol? type)
    {
        return type;
    }

    [return: NotNullIfNotNull(nameof(label))]
    protected virtual LabelSymbol? VisitLabelSymbol(LabelSymbol? label)
    {
        return label;
    }

    [return: NotNullIfNotNull(nameof(parameter))]
    protected virtual ConstantParameterSymbol? VisitConstantParameterSymbol(ConstantParameterSymbol? parameter)
    {
        return parameter;
    }

    protected virtual ImmutableArray<T> VisitList<T>(ImmutableArray<T> list)
        where T : BoundNode
    {
        return VisitNodeGroup(list, this, static (t, n) => (T)t.Visit(n));
    }

    protected virtual ImmutableArray<BoundFieldInitializer> VisitList(ImmutableArray<BoundFieldInitializer> list)
    {
        return VisitNodeGroup(list, this, static (t, f) => t.VisitFieldInitializer(f));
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

    protected virtual BoundFieldInitializer VisitFieldInitializer(BoundFieldInitializer fieldInitializer)
    {
        var newVariable = VisitVariableOrPropertySymbol(fieldInitializer.Field);
        var newValue = Visit(fieldInitializer.Value);
        return new BoundFieldInitializer(newVariable, newValue);
    }
}
