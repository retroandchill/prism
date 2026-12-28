// @file IEnumOrdinalSymbolData.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using ConstantValue = Prism.Semantic.Constants.ConstantValue;

namespace Prism.Symbols.Data;

internal interface IEnumOrdinalSymbolData : IValueSymbolData
{
    new EnumOrdinalSymbol PublicSymbol { get; }
    public ConstantValue Value { get; }

    public int Ordinal { get; }

    new EnumOrdinalSymbol OriginalDefinition => PublicSymbol;
}
