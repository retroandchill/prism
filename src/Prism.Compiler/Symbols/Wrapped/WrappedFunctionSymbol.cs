// @file WrappedFunctionSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Prism.BoundTree;
using Prism.BoundTree.Symbols;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;
using Prism.Utils;

namespace Prism.Compiler.Symbols.Wrapped;

internal abstract class WrappedFunctionSymbol
    : WrappedSymbol,
        IGenericSymbolData<FunctionSymbol>,
        IBoundFunctionSymbolData
{
    protected WrappedFunctionSymbol(FunctionSymbol underlyingSymbol)
        : base(underlyingSymbol)
    {
        PublicSymbol = new FunctionSymbol(this);
    }

    protected new FunctionSymbol UnderlyingSymbol => Unsafe.As<FunctionSymbol>(base.UnderlyingSymbol);

    public new FunctionSymbol PublicSymbol
    {
        get => Unsafe.As<FunctionSymbol>(base.PublicSymbol);
        private init => base.PublicSymbol = value;
    }

    public virtual FunctionSymbol ConstructedFrom => PublicSymbol;

    public FunctionSymbol Construct(params ImmutableArray<GenericArgument> genericArguments)
    {
        return SymbolConstruction.Construct(PublicSymbol, genericArguments);
    }

    public new FunctionSymbol OriginalDefinition => UnderlyingSymbol.OriginalDefinition;

    protected abstract override FunctionSymbol GetOriginalDefinition();

    public virtual FunctionKind Kind => UnderlyingSymbol.Kind;
    public virtual AbiKind AbiKind => UnderlyingSymbol.AbiKind;
    public virtual bool IsExtern => UnderlyingSymbol.IsExtern;
    public virtual bool IsDefaultDefined => UnderlyingSymbol.IsDefaultDefined;
    public virtual TypeSymbol ReturnType => UnderlyingSymbol.ReturnType;
    public virtual ReceiverQualifier ReceiverQualifier => UnderlyingSymbol.ReceiverQualifier;
    public virtual TypeSymbol? ReceiverType => UnderlyingSymbol.ReceiverType;
    public abstract ImmutableArray<ParameterSymbol> Parameters { get; }

    public virtual bool IsGeneric => UnderlyingSymbol.IsGeneric;
    public virtual bool IsConcrete => UnderlyingSymbol.IsConcrete;
    public virtual int Arity => UnderlyingSymbol.Arity;
    public abstract ImmutableArray<GenericParameterSymbol> GenericParameters { get; }

    public virtual Symbol? AssociatedSymbol => UnderlyingSymbol.AssociatedSymbol;

    public ImmutableArray<GenericArgument> GenericArguments
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this => @this.ComputeGenericArguments()); }
        protected init;
    }

    protected virtual ImmutableArray<GenericArgument> ComputeGenericArguments()
    {
        return [.. GenericParameters.Select(p => (GenericArgument)p)];
    }

    public virtual BoundFunctionBody GetBoundBody(CancellationToken cancellationToken = default)
    {
        var original = UnderlyingSymbol.GetBoundBody(cancellationToken);
        return original.HasBody
            ? new BoundFunctionBody(
                PublicSymbol,
                original.Location,
                original.Body,
                original.Analysis,
                original.Diagnostics
            )
            : new BoundFunctionBody(PublicSymbol, original.Location, original.Diagnostics);
    }
}
