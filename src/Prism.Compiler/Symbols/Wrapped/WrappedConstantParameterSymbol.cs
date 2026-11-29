// @file WrappedConstantParameterSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;

namespace Prism.Compiler.Symbols.Wrapped;

internal abstract class WrappedConstantParameterSymbol : WrappedSymbol, IConstantParameterSymbolData
{
    protected WrappedConstantParameterSymbol(ConstantParameterSymbol underlyingSymbol)
        : base(underlyingSymbol)
    {
        PublicSymbol = new ConstantParameterSymbol(this);
    }

    protected new ConstantParameterSymbol UnderlyingSymbol => Unsafe.As<ConstantParameterSymbol>(base.UnderlyingSymbol);

    GenericParameterSymbol IGenericParameterSymbolData.PublicSymbol => PublicSymbol;

    ValueSymbol IValueSymbolData.PublicSymbol => PublicSymbol;
    public new ConstantParameterSymbol PublicSymbol
    {
        get => Unsafe.As<ConstantParameterSymbol>(base.PublicSymbol);
        private init => base.PublicSymbol = value;
    }

    GenericParameterSymbol IGenericParameterSymbolData.OriginalDefinition => OriginalDefinition;
    ValueSymbol IValueSymbolData.OriginalDefinition => OriginalDefinition;
    public new ConstantParameterSymbol OriginalDefinition => GetOriginalDefinition();

    protected abstract override ConstantParameterSymbol GetOriginalDefinition();

    public virtual int Ordinal => UnderlyingSymbol.Ordinal;
    public virtual FunctionSymbol? ContainingFunction => UnderlyingSymbol.ContainingFunction;

    public virtual TypeSymbol Type => UnderlyingSymbol.Type;
    public virtual bool IsMutable => UnderlyingSymbol.IsMutable;
}
