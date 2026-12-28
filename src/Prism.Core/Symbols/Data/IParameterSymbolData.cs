// @file IParameterSymbolData.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using ConstantValue = Prism.Semantic.Constants.ConstantValue;

namespace Prism.Symbols.Data;

public closed record ParameterDefault;

public sealed record ConstantParameterDefault(ConstantValue Value) : ParameterDefault;

internal interface IParameterSymbolData : IValueSymbolData
{
    new ParameterSymbol PublicSymbol { get; }

    int Ordinal { get; }

    [MemberNotNullWhen(true, nameof(DefaultValue))]
    bool HasDefaultValue { get; }

    ParameterDefault? DefaultValue { get; }

    FunctionSymbol? ContainingFunction { get; }

    PropertySymbol? ContainingProperty { get; }

    new ParameterSymbol OriginalDefinition => PublicSymbol;
}
