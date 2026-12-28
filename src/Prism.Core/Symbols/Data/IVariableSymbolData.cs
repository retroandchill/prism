// @file IVariableSymbolData.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using ConstantValue = Prism.Semantic.Constants.ConstantValue;

namespace Prism.Symbols.Data;

internal interface IVariableSymbolData : IValueSymbolData
{
    new VariableSymbol PublicSymbol { get; }

    VariableKind Kind { get; }

    bool HasInitializer { get; }

    ConstantValue? ConstantValue { get; }

    Symbol? AssociatedSymbol => null;

    new VariableSymbol OriginalDefinition => PublicSymbol;
}

internal interface ILocalVariableSymbolData : IVariableSymbolData
{
    FunctionSymbol ContainingFunction { get; }
}
