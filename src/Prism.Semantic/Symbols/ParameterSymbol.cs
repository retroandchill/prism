// @file ParameterSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using Cysharp.Text;
using Prism.Semantic.Symbols.Data;

namespace Prism.Semantic.Symbols;

public sealed class ParameterSymbol : ValueSymbol
{
    internal ParameterSymbol(IParameterSymbolData data)
        : base(data) { }

    internal new IParameterSymbolData Data => Unsafe.As<IParameterSymbolData>(base.Data);

    public int Ordinal => Data.Ordinal;

    public FunctionSymbol? ContainingFunction => Data.ContainingFunction;

    public PropertySymbol? ContainingProperty => Data.ContainingProperty;

    [MemberNotNullWhen(true, nameof(DefaultValue))]
    public bool HasDefaultValue => Data.HasDefaultValue;

    public ParameterDefault? DefaultValue => Data.DefaultValue;

    public new ParameterSymbol OriginalDefinition => Data.OriginalDefinition;

    public override void WriteDisplayString(ref Utf16ValueStringBuilder builder)
    {
        builder.Append(Name);
        builder.Append(": ");
        Type.WriteDisplayString(ref builder);
    }
}
