// @file IGenericParameterSymbolData.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

namespace Prism.Semantic.Symbols.Data;

internal interface IGenericParameterSymbolData : ISymbolData
{
    new GenericParameterSymbol PublicSymbol { get; }

    int Ordinal { get; }

    FunctionSymbol? ContainingFunction => ContainingSymbol as FunctionSymbol;

    new GenericParameterSymbol OriginalDefinition => PublicSymbol;
}
