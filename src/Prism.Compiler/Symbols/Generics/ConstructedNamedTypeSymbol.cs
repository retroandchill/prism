// @file ConstructedNamedTypeSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Prism.Compiler.Symbols.Substituted;
using Prism.Semantic.Symbols;
using Prism.Utils;

namespace Prism.Compiler.Symbols.Generics;

internal sealed class ConstructedNamedTypeSymbol : SubstitutedNamedTypeSymbol
{
    public ConstructedNamedTypeSymbol(NamedTypeSymbol constructedFrom, ImmutableArray<GenericArgument> genericArguments)
        : base(
            constructedFrom.ContainingMemberContainer.RequireNonNull(),
            constructedFrom.OriginalDefinition,
            new SubstitutionMap(
                constructedFrom.ContainingMemberContainer,
                constructedFrom.GenericParameters,
                genericArguments
            ),
            constructedFrom
        )
    {
        GenericArguments = genericArguments;
        IsConcrete = GenericArguments.All(g => g.IsConcrete);
    }

    public override bool IsConcrete { get; }
}
