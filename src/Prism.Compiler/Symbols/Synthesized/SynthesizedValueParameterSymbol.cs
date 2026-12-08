// @file SynthesizedValueParameterSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;

namespace Prism.Compiler.Symbols.Synthesized;

internal sealed class SynthesizedValueParameterSymbol : SynthesizedSymbol, IParameterSymbolData
{
    private readonly PropertySymbol _associatedProperty;

    public SynthesizedValueParameterSymbol(
        Compilation declaringCompilation,
        FunctionSymbol functionSymbol,
        PropertySymbol associatedProperty,
        int ordinal
    )
        : base(declaringCompilation)
    {
        ContainingFunction = functionSymbol;
        _associatedProperty = associatedProperty;
        PublicSymbol = new ParameterSymbol(this);
        Ordinal = ordinal;
    }

    public override string Name => CommonNames.Value;

    public new ParameterSymbol PublicSymbol
    {
        get => Unsafe.As<ParameterSymbol>(base.PublicSymbol);
        private init => base.PublicSymbol = value;
    }
    ValueSymbol IValueSymbolData.PublicSymbol => PublicSymbol;

    public int Ordinal { get; }
    public bool HasDefaultValue => false;
    public ParameterDefault? DefaultValue => null;
    public override Symbol ContainingSymbol => ContainingFunction;
    public FunctionSymbol ContainingFunction { get; }
    public PropertySymbol? ContainingProperty => null;
    public TypeSymbol Type => _associatedProperty.Type;
    public bool IsMutable => false;
}
