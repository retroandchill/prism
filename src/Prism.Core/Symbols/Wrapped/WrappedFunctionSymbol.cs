// @file WrappedFunctionSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Prism.BoundTree;
using Prism.Syntax;
using Prism.Text;
using Prism.Utils;

namespace Prism.Symbols.Wrapped;

internal abstract class WrappedFunctionSymbol(
    FunctionSymbol underlyingSymbol,
    ImmutableArray<GenericArgument> genericArguments
) : FunctionSymbol
{
    protected FunctionSymbol UnderlyingSymbol { get; } = underlyingSymbol;

    public override string Name => UnderlyingSymbol.Name;
    public override string MetadataName => UnderlyingSymbol.MetadataName;
    public override Symbol? ContainingSymbol => UnderlyingSymbol.ContainingSymbol;

    public override ImmutableArray<Location> Locations => UnderlyingSymbol.Locations;

    public override DeclaredVisibility DeclaredVisibility => UnderlyingSymbol.DeclaredVisibility;
    public override bool IsFileLocal => UnderlyingSymbol.IsFileLocal;
    public override bool IsImplicitlyDeclared => UnderlyingSymbol.IsImplicitlyDeclared;

    public override bool IsDefinedInSourceTree(ISourceDocument tree, TextSpan? definedWithin)
    {
        return UnderlyingSymbol.IsDefinedInSourceTree(tree, definedWithin);
    }

    public override ImmutableArray<AttributeData> GetAttributes()
    {
        return UnderlyingSymbol.GetAttributes();
    }

    internal override Compilation? DeclaringCompilation => UnderlyingSymbol.DeclaringCompilation;
    public override ImmutableArray<SyntaxReference> DeclaringSyntaxReferences =>
        UnderlyingSymbol.DeclaringSyntaxReferences;

    protected abstract override FunctionSymbol GetOriginalDefinition();

    public override FunctionKind Kind => UnderlyingSymbol.Kind;
    public override AbiKind AbiKind => UnderlyingSymbol.AbiKind;
    public override bool IsExtern => UnderlyingSymbol.IsExtern;
    public override bool IsDefaultDefined => UnderlyingSymbol.IsDefaultDefined;
    public override TypeSymbol ReturnType => UnderlyingSymbol.ReturnType;
    public override ReceiverQualifier ReceiverQualifier => UnderlyingSymbol.ReceiverQualifier;
    public override TypeSymbol? ReceiverType => UnderlyingSymbol.ReceiverType;

    public override bool IsGeneric => UnderlyingSymbol.IsGeneric;
    public override bool IsConcrete => UnderlyingSymbol.IsConcrete;
    public override int Arity => UnderlyingSymbol.Arity;

    public override Symbol? AssociatedSymbol => UnderlyingSymbol.AssociatedSymbol;

    public sealed override ImmutableArray<GenericArgument> GenericArguments
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this => @this.ComputeGenericArguments()); }
    } = genericArguments.NullToEmpty();

    protected virtual ImmutableArray<GenericArgument> ComputeGenericArguments()
    {
        return [.. GenericParameters.Select(p => (GenericArgument)p)];
    }

    internal override BoundFunctionBody GetBoundBody(CancellationToken cancellationToken = default)
    {
        var original = UnderlyingSymbol.GetBoundBody(cancellationToken);
        return original.HasBody
            ? new BoundFunctionBody(this, original.Location, original.Body, original.Analysis, original.Diagnostics)
            : new BoundFunctionBody(this, original.Location, original.Diagnostics);
    }
}
