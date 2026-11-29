// @file WrappedSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;
using Prism.Text;

namespace Prism.Compiler.Symbols.Wrapped;

internal abstract class WrappedSymbol(Symbol underlyingSymbol)
    : IVisibilityGuardedSymbolData,
        ILocatableSymbolData,
        IDeclaredSymbolData,
        IAttributeHolderSymbolData
{
    protected Symbol UnderlyingSymbol { get; } = underlyingSymbol;
    public Symbol PublicSymbol { get; protected init; } = null!;

    public virtual string Name => UnderlyingSymbol.Name;
    public virtual string MetadataName => UnderlyingSymbol.MetadataName;
    public virtual Symbol? ContainingSymbol => UnderlyingSymbol.ContainingSymbol;
    public virtual AssemblySymbol? ContainingAssembly => UnderlyingSymbol.ContainingAssembly;
    public virtual NamespaceSymbol? ContainingNamespace => UnderlyingSymbol.ContainingNamespace;
    public virtual TypeSymbol? ContainingType => UnderlyingSymbol.ContainingType;
    public virtual MemberContainerSymbol? ContainingMemberContainer => UnderlyingSymbol.ContainingMemberContainer;
    public Symbol OriginalDefinition => GetOriginalDefinition();

    protected abstract Symbol GetOriginalDefinition();

    public virtual ImmutableArray<Location> Locations => UnderlyingSymbol.Locations;

    public virtual DeclaredVisibility DeclaredVisibility => UnderlyingSymbol.DeclaredVisibility;
    public virtual bool IsImplicitlyDeclared => UnderlyingSymbol.IsImplicitlyDeclared;

    public virtual bool IsDefinedInSourceTree(ISourceDocument tree, TextSpan? definedWithin)
    {
        return UnderlyingSymbol.IsDefinedInSourceTree(tree, definedWithin);
    }

    public virtual ImmutableArray<AttributeData> GetAttributes()
    {
        return UnderlyingSymbol.GetAttributes();
    }
}
