// @file SynthesizedLocalVariableSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using Prism.Constants;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;

namespace Prism.Compiler.Symbols.Synthesized;

internal sealed class SynthesizedLocalVariableSymbol : SynthesizedSymbol, ILocalVariableSymbolData
{
    public SynthesizedLocalVariableSymbol(
        Compilation declaringCompilation,
        TypeSymbol type,
        FunctionSymbol containingFunction
    )
        : base(declaringCompilation)
    {
        Type = type;
        ContainingFunction = containingFunction;
        PublicSymbol = new VariableSymbol(this);
    }

    public override string Name => "tmp";

    public new VariableSymbol PublicSymbol
    {
        get => Unsafe.As<VariableSymbol>(base.PublicSymbol);
        private init => base.PublicSymbol = value;
    }
    ValueSymbol IValueSymbolData.PublicSymbol => PublicSymbol;

    public VariableKind Kind => VariableKind.Local;
    public bool HasInitializer => false;
    public ConstantValue? ConstantValue => null;
    public TypeSymbol Type { get; }
    public bool IsMutable => true;
    public override Symbol ContainingSymbol => ContainingFunction;
    public FunctionSymbol ContainingFunction { get; }
}
