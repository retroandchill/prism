// @file IFunctionSymbolData.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Prism.Semantic.Symbols.Data;

internal interface IFunctionSymbolData : ISymbolData
{
    new FunctionSymbol PublicSymbol { get; }
    FunctionKind Kind { get; }

    AbiKind AbiKind { get; }

    bool IsExtern { get; }

    bool IsDefaultDefined { get; }

    bool IsConcrete { get; }

    Symbol? AssociatedSymbol => null;

    TypeSymbol ReturnType { get; }

    ReceiverQualifier ReceiverQualifier { get; }

    TypeSymbol? ReceiverType { get; }

    TypeSymbol? LoweredReceiverType => ReceiverType;

    ImmutableArray<ParameterSymbol> Parameters { get; }

    new FunctionSymbol OriginalDefinition => PublicSymbol;
}
