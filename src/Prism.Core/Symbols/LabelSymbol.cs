// @file LabelSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using Cysharp.Text;

namespace Prism.Symbols;

public abstract class LabelSymbol : Symbol
{
    public sealed override Symbol ContainingSymbol => ContainingFunction;

    public abstract FunctionSymbol ContainingFunction { get; }

    public override void WriteDisplayString(ref Utf16ValueStringBuilder builder)
    {
        builder.Append(Name);
    }
}
