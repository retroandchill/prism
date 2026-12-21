// @file WrappedEnumOrdinalSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using Prism.Constants;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;

namespace Prism.Compiler.Symbols.Wrapped;

internal abstract class WrappedEnumOrdinalSymbol : WrappedSymbol, IEnumOrdinalSymbolData
{
    protected WrappedEnumOrdinalSymbol(EnumOrdinalSymbol underlyingSymbol)
        : base(underlyingSymbol)
    {
        PublicSymbol = new EnumOrdinalSymbol(this);
    }

    protected new EnumOrdinalSymbol UnderlyingSymbol => Unsafe.As<EnumOrdinalSymbol>(base.UnderlyingSymbol);

    public new EnumOrdinalSymbol PublicSymbol
    {
        get => Unsafe.As<EnumOrdinalSymbol>(base.PublicSymbol);
        private init => base.PublicSymbol = value;
    }
    ValueSymbol IValueSymbolData.PublicSymbol => PublicSymbol;

    public new EnumOrdinalSymbol OriginalDefinition => GetOriginalDefinition();
    ValueSymbol IValueSymbolData.OriginalDefinition => OriginalDefinition;

    protected abstract override EnumOrdinalSymbol GetOriginalDefinition();

    public abstract TypeSymbol Type { get; }
    public virtual ConstantValue Value => UnderlyingSymbol.Value;
    public virtual int Ordinal => UnderlyingSymbol.Ordinal;
    public virtual bool IsMutable => UnderlyingSymbol.IsMutable;
}
