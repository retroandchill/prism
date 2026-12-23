// @file IntermediateBindingTypeSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;

namespace Prism.BoundTree.Symbols.Intermediate;

internal closed class IntermediateBindingTypeSymbol : INamedTypeSymbolData
{
    public abstract string Name { get; }
    public abstract NamedTypeKind Kind { get; }
    public ImmutableArray<TypeSymbol> Concepts => [];
    public bool IsConcrete => false;
    public ImmutableArray<NamedTypeSymbol> NestedTypes => [];
    public ImmutableArray<TypeAliasSymbol> TypeAliases => [];
    public ImmutableArray<VariableSymbol> Fields => [];
    public ImmutableArray<FunctionSymbol> Methods => [];
    public ImmutableArray<PropertySymbol> Properties => [];

    public Symbol? ContainingSymbol => null;

    public TypeSizeKind SizeKind => TypeSizeKind.Indeterminate;
    public bool IsDefaultConstructible => false;
    public SpecialOperationKind DestructorKind => SpecialOperationKind.NonApplicable;
    public NamedTypeSymbol PublicSymbol { get; }
    Symbol ISymbolData.PublicSymbol => PublicSymbol;
    TypeSymbol ITypeSymbolData.PublicSymbol => PublicSymbol;

    protected IntermediateBindingTypeSymbol()
    {
        PublicSymbol = new NamedTypeSymbol(this);
    }
}
