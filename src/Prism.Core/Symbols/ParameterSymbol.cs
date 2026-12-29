// @file ParameterSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using Cysharp.Text;
using Prism.Semantic.Constants;

namespace Prism.Symbols;

public closed record ParameterDefault;

public sealed record ConstantParameterDefault(ConstantValue Value) : ParameterDefault;

public abstract class ParameterSymbol : ValueSymbol
{
    public abstract int Ordinal { get; }

    public abstract FunctionSymbol? ContainingFunction { get; }

    public abstract PropertySymbol? ContainingProperty { get; }

    [MemberNotNullWhen(true, nameof(DefaultValue))]
    public abstract bool HasDefaultValue { get; }

    public abstract ParameterDefault? DefaultValue { get; }

    public new ParameterSymbol OriginalDefinition => GetOriginalDefinition();

    protected override ParameterSymbol GetOriginalDefinition() => this;

    public override void WriteDisplayString(ref Utf16ValueStringBuilder builder)
    {
        builder.Append(Name);
        builder.Append(": ");
        Type.WriteDisplayString(ref builder);
    }
}
