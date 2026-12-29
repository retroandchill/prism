// @file MemberContainerSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Prism.Symbols;

public closed class MemberContainerSymbol : Symbol
{
    public virtual ImmutableArray<Symbol> GetMembers()
    {
        return [];
    }

    public virtual ImmutableArray<Symbol> GetMembers(string name)
    {
        return GetMembers(name.AsSpan());
    }

    public virtual ImmutableArray<Symbol> GetMembers(ReadOnlySpan<char> name)
    {
        return [];
    }

    public virtual ImmutableArray<TSymbol> GetMembers<TSymbol>()
        where TSymbol : Symbol
    {
        return [];
    }

    public virtual ImmutableArray<TSymbol> GetMembers<TSymbol>(string name)
        where TSymbol : Symbol
    {
        return GetMembers<TSymbol>(name.AsSpan());
    }

    public virtual ImmutableArray<TSymbol> GetMembers<TSymbol>(ReadOnlySpan<char> name)
        where TSymbol : Symbol
    {
        return [];
    }
}
