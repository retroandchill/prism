// @file ConceptImplementations.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Frozen;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;

namespace Prism.Semantic;

internal sealed class ConceptImplementations
{
    public required FrozenDictionary<FunctionSymbol, FunctionSymbol> Methods { get; init; }

    public required FrozenDictionary<PropertySymbol, PropertySymbol> Properties { get; init; }

    public static ConceptImplementations Empty { get; } = new() { Methods = [], Properties = [] };
}

internal interface IConceptImplementingTypeSymbolData : ITypeSymbolData
{
    ConceptImplementations GetConceptImplementations();
}
