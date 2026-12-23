// @file ITypeSymbolData.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Prism.Semantic.Symbols.Data;

internal interface ITypeSymbolData : ISymbolData
{
    new TypeSymbol PublicSymbol { get; }

    SpecialType SpecialType => SpecialType.None;

    bool IsErrorType => false;

    bool IsNullType => false;

    TypeSizeKind SizeKind { get; }

    bool IsDefaultConstructible { get; }

    SpecialOperationKind DestructorKind { get; }

    ImmutableArray<TypeSymbol> AllConcepts => [];

    new TypeSymbol OriginalDefinition => PublicSymbol;
}
