// @file SynthesizedLabelSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace Prism.Symbols.Synthesized;

internal sealed class SynthesizedLabelSymbol(Compilation compilation, FunctionSymbol containingFunction) : LabelSymbol
{
    internal override Compilation? DeclaringCompilation { get; } = compilation;

    public override string Name => "";

    public override FunctionSymbol ContainingFunction { get; } = containingFunction;
}
