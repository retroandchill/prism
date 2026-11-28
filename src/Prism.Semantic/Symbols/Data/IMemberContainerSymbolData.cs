// @file IMemberContainerSymbolData.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Prism.Semantic.Symbols.Data;

internal interface IMemberContainerSymbolData : ISymbolData
{
    new MemberContainerSymbol PublicSymbol { get; }

    ImmutableArray<Symbol> GetMembers();

    ImmutableArray<Symbol> GetMembers(string name) => GetMembers(name.AsSpan());

    ImmutableArray<Symbol> GetMembers(ReadOnlySpan<char> name);

    new MemberContainerSymbol OriginalDefinition => PublicSymbol;
}
