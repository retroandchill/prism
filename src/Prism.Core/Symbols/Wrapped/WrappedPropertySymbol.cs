// @file WrappedPropertySymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Prism.Syntax;
using Prism.Text;

namespace Prism.Symbols.Wrapped;

internal abstract class WrappedPropertySymbol(PropertySymbol underlyingSymbol) : PropertySymbol
{
    protected PropertySymbol UnderlyingSymbol { get; } = underlyingSymbol;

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

    protected abstract override PropertySymbol GetOriginalDefinition();

    public override TypeSymbol Type => UnderlyingSymbol.Type;
    public override bool IsMutable => UnderlyingSymbol.IsMutable;
    public override bool IsStatic => UnderlyingSymbol.IsStatic;
    public override bool IsReadOnly => UnderlyingSymbol.IsReadOnly;
    public override bool IsWriteOnly => UnderlyingSymbol.IsWriteOnly;
    public override bool IsIndexer => UnderlyingSymbol.IsIndexer;
    public override bool HasInitializer => UnderlyingSymbol.HasInitializer;
}
