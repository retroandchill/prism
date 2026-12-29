// @file EnumOrdinalSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using Cysharp.Text;
using Prism.Semantic.Constants;

namespace Prism.Symbols;

public abstract class EnumOrdinalSymbol : ValueSymbol
{
    public abstract ConstantValue Value { get; }

    public abstract int Ordinal { get; }

    public new EnumOrdinalSymbol OriginalDefinition => GetOriginalDefinition();

    protected override EnumOrdinalSymbol GetOriginalDefinition()
    {
        return this;
    }

    public override void WriteDisplayString(ref Utf16ValueStringBuilder builder)
    {
        if (
            ContainingSymbol
            is not null
                and not AssemblySymbol
                and not FunctionSymbol
                and NamespaceSymbol { IsGlobal: false }
        )
        {
            ContainingSymbol.WriteDisplayString(ref builder);
            builder.Append("::");
        }

        builder.Append(Name);
    }
}
