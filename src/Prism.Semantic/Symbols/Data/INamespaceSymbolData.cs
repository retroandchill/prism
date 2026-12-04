// @file INamespaceSymbolData.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Prism.Semantic.Symbols.Data;

public enum NamespaceKind
{
    Assembly,
    Compilation,
}

internal interface INamespaceSymbolData : IMemberContainerSymbolData
{
    NamespaceKind NamespaceKind { get; }

    new NamespaceSymbol PublicSymbol { get; }

    ImmutableArray<NamespaceSymbol> NestedNamespaces { get; }

    ImmutableArray<NamedTypeSymbol> Types { get; }

    ImmutableArray<TypeAliasSymbol> TypeAliases { get; }

    ImmutableArray<VariableSymbol> GlobalVariables { get; }

    ImmutableArray<FunctionSymbol> Functions { get; }
}
