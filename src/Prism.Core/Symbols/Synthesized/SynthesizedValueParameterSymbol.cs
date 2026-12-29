// @file SynthesizedValueParameterSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace Prism.Symbols.Synthesized;

internal sealed class SynthesizedValueParameterSymbol : ParameterSymbol
{
    private readonly PropertySymbol _associatedProperty;

    public SynthesizedValueParameterSymbol(
        Compilation declaringCompilation,
        FunctionSymbol functionSymbol,
        PropertySymbol associatedProperty,
        int ordinal
    )
    {
        DeclaringCompilation = declaringCompilation;
        ContainingFunction = functionSymbol;
        _associatedProperty = associatedProperty;
        Ordinal = ordinal;
    }

    internal override Compilation DeclaringCompilation { get; }

    public override string Name => CommonNames.Value;

    public override int Ordinal { get; }
    public override bool HasDefaultValue => false;
    public override ParameterDefault? DefaultValue => null;
    public override Symbol ContainingSymbol => ContainingFunction;
    public override FunctionSymbol ContainingFunction { get; }
    public override PropertySymbol? ContainingProperty => null;
    public override TypeSymbol Type => _associatedProperty.Type;
    public override bool IsMutable => false;
}
