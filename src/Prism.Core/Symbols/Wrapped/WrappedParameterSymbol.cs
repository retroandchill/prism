// @file WrappedParameterSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Prism.Syntax;
using Prism.Text;

namespace Prism.Symbols.Wrapped;

internal abstract class WrappedParameterSymbol(ParameterSymbol underlyingSymbol) : ParameterSymbol
{
    public ParameterSymbol UnderlyingSymbol { get; } = underlyingSymbol;

    public override string Name => UnderlyingSymbol.Name;
    public override string MetadataName => UnderlyingSymbol.MetadataName;
    public override Symbol? ContainingSymbol => UnderlyingSymbol.ContainingSymbol;

    public override ImmutableArray<Location> Locations => UnderlyingSymbol.Locations;

    public override Accessibility DeclaredAccessibility => UnderlyingSymbol.DeclaredAccessibility;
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

    protected abstract override ParameterSymbol GetOriginalDefinition();

    public override TypeSymbol Type => UnderlyingSymbol.Type;
    public override bool IsMutable => UnderlyingSymbol.IsMutable;

    public override int Ordinal => UnderlyingSymbol.Ordinal;
    public override bool HasDefaultValue => UnderlyingSymbol.HasDefaultValue;
    public override ParameterDefault? DefaultValue => UnderlyingSymbol.DefaultValue;
    public override FunctionSymbol? ContainingFunction => UnderlyingSymbol.ContainingFunction;
    public override PropertySymbol? ContainingProperty => UnderlyingSymbol.ContainingProperty;
}
