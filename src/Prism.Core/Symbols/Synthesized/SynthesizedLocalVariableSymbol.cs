// @file SynthesizedLocalVariableSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using ConstantValue = Prism.Semantic.Constants.ConstantValue;

namespace Prism.Symbols.Synthesized;

internal sealed class SynthesizedLocalVariableSymbol(
    Compilation declaringCompilation,
    TypeSymbol type,
    FunctionSymbol containingFunction
) : VariableSymbol
{
    internal override Compilation DeclaringCompilation { get; } = declaringCompilation;

    public override string Name => "tmp";

    public override VariableKind Kind => VariableKind.Local;
    public override bool HasInitializer => false;
    public override ConstantValue? ConstantValue => null;
    public override TypeSymbol Type { get; } = type;
    public override bool IsMutable => true;
    public override Symbol ContainingSymbol => ContainingFunction;
    public override FunctionSymbol ContainingFunction { get; } = containingFunction;
}
