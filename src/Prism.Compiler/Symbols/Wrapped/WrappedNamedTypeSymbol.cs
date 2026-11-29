// @file WrappedNamedTypeSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;

namespace Prism.Compiler.Symbols.Wrapped;

internal abstract class WrappedNamedTypeSymbol : WrappedSymbol, INamedTypeSymbolData, IMemberContainerSymbolData
{
    protected WrappedNamedTypeSymbol(NamedTypeSymbol underlyingSymbol)
        : base(underlyingSymbol)
    {
        PublicSymbol = new NamedTypeSymbol(this);
    }

    protected new NamedTypeSymbol UnderlyingSymbol => Unsafe.As<NamedTypeSymbol>(base.UnderlyingSymbol);

    TypeSymbol ITypeSymbolData.PublicSymbol => PublicSymbol;
    MemberContainerSymbol IMemberContainerSymbolData.PublicSymbol => PublicSymbol;

    public new NamedTypeSymbol PublicSymbol
    {
        get => Unsafe.As<NamedTypeSymbol>(base.PublicSymbol);
        private init => base.PublicSymbol = value;
    }

    TypeSymbol ITypeSymbolData.OriginalDefinition => OriginalDefinition;
    public new NamedTypeSymbol OriginalDefinition => GetOriginalDefinition();

    protected abstract override NamedTypeSymbol GetOriginalDefinition();

    public virtual NamedTypeKind Kind => UnderlyingSymbol.Kind;

    public virtual bool IsDynamicallySized => UnderlyingSymbol.IsDynamicallySized;
    public virtual bool IsDefaultConstructible => UnderlyingSymbol.IsDefaultConstructible;

    public abstract ImmutableArray<Symbol> GetMembers();
    public abstract ImmutableArray<Symbol> GetMembers(string name);
    public abstract ImmutableArray<Symbol> GetMembers(ReadOnlySpan<char> name);
}
