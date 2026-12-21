// @file WrappedSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;
using Prism.Syntax;
using Prism.Text;

namespace Prism.Compiler.Symbols.Wrapped;

internal abstract class WrappedSymbol(Symbol underlyingSymbol)
    : IVisibilityGuardedSymbolData,
        ILocatableSymbolData,
        IDeclaredSymbolData,
        IAttributeHolderSymbolData,
        ICompiledSymbolData
{
    protected Symbol UnderlyingSymbol { get; } = underlyingSymbol;
    public Symbol PublicSymbol { get; protected init; } = null!;

    public virtual string Name => UnderlyingSymbol.Name;
    public virtual string MetadataName => UnderlyingSymbol.MetadataName;
    public virtual Symbol? ContainingSymbol => UnderlyingSymbol.ContainingSymbol;

    public virtual AssemblySymbol? ContainingAssembly
    {
        get
        {
            var containing = ContainingSymbol;
            var container = containing as AssemblySymbol;
            return ReferenceEquals(containing, container) ? container : containing?.ContainingAssembly;
        }
    }

    public virtual NamespaceSymbol? ContainingNamespace
    {
        get
        {
            var containing = ContainingSymbol;
            var container = containing as NamespaceSymbol;
            return ReferenceEquals(containing, container) ? container : containing?.ContainingNamespace;
        }
    }

    public virtual NamedTypeSymbol? ContainingType
    {
        get
        {
            var containing = ContainingSymbol;
            var container = containing as NamedTypeSymbol;
            return ReferenceEquals(containing, container) ? container : containing?.ContainingType;
        }
    }

    public virtual MemberContainerSymbol? ContainingMemberContainer
    {
        get
        {
            var containing = ContainingSymbol;
            var container = containing as MemberContainerSymbol;
            return ReferenceEquals(containing, container) ? container : containing?.ContainingMemberContainer;
        }
    }
    public Symbol OriginalDefinition => GetOriginalDefinition();

    protected abstract Symbol GetOriginalDefinition();

    public virtual ImmutableArray<Location> Locations => UnderlyingSymbol.Locations;

    public virtual DeclaredVisibility DeclaredVisibility => UnderlyingSymbol.DeclaredVisibility;
    public virtual bool IsFileLocal => UnderlyingSymbol.IsFileLocal;
    public virtual bool IsImplicitlyDeclared => UnderlyingSymbol.IsImplicitlyDeclared;

    public virtual bool IsDefinedInSourceTree(ISourceDocument tree, TextSpan? definedWithin)
    {
        return UnderlyingSymbol.IsDefinedInSourceTree(tree, definedWithin);
    }

    public virtual ImmutableArray<AttributeData> GetAttributes()
    {
        return UnderlyingSymbol.GetAttributes();
    }

    public virtual Compilation? DeclaringCompilation => UnderlyingSymbol.DeclaringCompilation;
    public virtual ImmutableArray<SyntaxReference> DeclaringSyntaxReferences =>
        UnderlyingSymbol.DeclaringSyntaxReferences;
}
