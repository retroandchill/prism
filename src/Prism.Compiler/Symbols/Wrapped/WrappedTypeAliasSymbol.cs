// @file WrappedTypeAliasSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;

namespace Prism.Compiler.Symbols.Wrapped;

internal abstract class WrappedTypeAliasSymbol : WrappedSymbol, ITypeAliasSymbolData, IMemberContainerSymbolData
{
    protected WrappedTypeAliasSymbol(TypeAliasSymbol underlyingSymbol)
        : base(underlyingSymbol)
    {
        PublicSymbol = new TypeAliasSymbol(this);
    }

    protected new TypeAliasSymbol UnderlyingSymbol => Unsafe.As<TypeAliasSymbol>(base.UnderlyingSymbol);

    public new TypeAliasSymbol PublicSymbol
    {
        get => Unsafe.As<TypeAliasSymbol>(base.PublicSymbol);
        private init => base.PublicSymbol = value;
    }

    TypeSymbol ITypeSymbolData.PublicSymbol => PublicSymbol;

    MemberContainerSymbol IMemberContainerSymbolData.PublicSymbol => PublicSymbol;

    TypeSymbol ITypeSymbolData.OriginalDefinition => OriginalDefinition;
    public new TypeAliasSymbol OriginalDefinition => GetOriginalDefinition();

    protected abstract override TypeAliasSymbol GetOriginalDefinition();

    public virtual TypeSymbol AliasedType => UnderlyingSymbol.AliasedType;

    public virtual TypeSizeKind SizeKind => UnderlyingSymbol.SizeKind;
    public virtual bool IsDefaultConstructible => UnderlyingSymbol.IsDefaultConstructible;
    public virtual SpecialOperationKind DestructorKind => UnderlyingSymbol.DestructorKind;

    public ImmutableArray<Symbol> GetMembers() => AliasedType.GetMembers();

    public ImmutableArray<Symbol> GetMembers(string name) => AliasedType.GetMembers(name);

    public ImmutableArray<Symbol> GetMembers(ReadOnlySpan<char> name) => AliasedType.GetMembers(name);

    public ImmutableArray<TSymbol> GetMembers<TSymbol>()
        where TSymbol : Symbol
    {
        return AliasedType.GetMembers<TSymbol>();
    }

    public ImmutableArray<TSymbol> GetMembers<TSymbol>(string name)
        where TSymbol : Symbol
    {
        return AliasedType.GetMembers<TSymbol>(name);
    }

    public ImmutableArray<TSymbol> GetMembers<TSymbol>(ReadOnlySpan<char> name)
        where TSymbol : Symbol
    {
        return AliasedType.GetMembers<TSymbol>(name);
    }
}
