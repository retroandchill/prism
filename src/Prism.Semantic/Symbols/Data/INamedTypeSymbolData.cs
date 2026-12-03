// @file INamedTypeSymbolData.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Prism.Semantic.Symbols.Data;

internal interface INamedTypeSymbolData : ITypeSymbolData
{
    new NamedTypeSymbol PublicSymbol { get; }

    NamedTypeKind Kind { get; }

    TypeSymbol? EnumUnderlyingType => null;

    ImmutableArray<NamedTypeSymbol> NestedTypes { get; }

    ImmutableArray<TypeAliasSymbol> TypeAliases { get; }

    ImmutableArray<VariableSymbol> Fields { get; }

    ImmutableArray<FunctionSymbol> Methods { get; }

    ImmutableArray<EnumOrdinalSymbol> EnumOrdinals => [];

    ImmutableArray<ParameterSymbol> AttributeParameters => [];

    new NamedTypeSymbol OriginalDefinition => PublicSymbol;

    ImmutableArray<NamedTypeSymbol> LookupNestedTypes(string name);

    ImmutableArray<TypeAliasSymbol> LookupTypeAliases(string name);

    ImmutableArray<VariableSymbol> LookupFields(string name);

    ImmutableArray<FunctionSymbol> LookupMethods(string name);

    ImmutableArray<EnumOrdinalSymbol> LookupEnumOrdinals(string name) => [];

    ImmutableArray<ParameterSymbol> LookupAttributeParameters(string name) => [];
}
