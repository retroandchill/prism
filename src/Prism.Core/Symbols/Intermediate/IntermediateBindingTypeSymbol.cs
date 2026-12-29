// @file IntermediateBindingTypeSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Prism.Symbols.Intermediate;

internal closed class IntermediateBindingTypeSymbol : NamedTypeSymbol
{
    public sealed override ImmutableArray<TypeSymbol> Concepts => [];
    public sealed override bool IsConcrete => false;
    public sealed override ImmutableArray<NamedTypeSymbol> NestedTypes => [];
    public sealed override ImmutableArray<TypeAliasSymbol> TypeAliases => [];
    public sealed override ImmutableArray<VariableSymbol> Fields => [];
    public sealed override ImmutableArray<FunctionSymbol> Methods => [];
    public sealed override ImmutableArray<PropertySymbol> Properties => [];

    public sealed override Symbol? ContainingSymbol => null;

    public sealed override TypeSizeKind SizeKind => TypeSizeKind.Indeterminate;
    public sealed override bool IsDefaultConstructible => false;
    public sealed override SpecialOperationKind DestructorKind => SpecialOperationKind.NonApplicable;
}
