// @file SymbolExtensions.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Diagnostics;

namespace Prism.Semantic.Symbols;

internal static class SymbolExtensions
{
    extension(NamedTypeSymbol type)
    {
        public NamedTypeSymbol ConstructIfGeneric(ImmutableArray<GenericArgument> genericArguments)
        {
            Debug.Assert(type.GenericParameters.IsEmpty == genericArguments.IsEmpty);
            return type.GenericParameters.IsEmpty ? type : type.Construct(genericArguments);
        }
    }
}
