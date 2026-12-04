// @file IGenericSymbolData.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Prism.Semantic.Symbols.Data;

internal interface IGenericSymbolData : ISymbolData
{
    bool IsGeneric { get; }

    bool IsConcrete { get; }

    int Arity { get; }

    ImmutableArray<GenericParameterSymbol> GenericParameters { get; }

    ImmutableArray<GenericArgument> GenericArguments { get; }
}

internal interface IGenericSymbolData<out T> : IGenericSymbolData
    where T : Symbol
{
    new T PublicSymbol { get; }

    T ConstructedFrom => PublicSymbol;

    T Construct(params ImmutableArray<GenericArgument> arguments);
}
