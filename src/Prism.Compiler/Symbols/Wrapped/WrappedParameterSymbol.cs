// @file WrappedParameterSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;

namespace Prism.Compiler.Symbols.Wrapped;

internal abstract class WrappedParameterSymbol : WrappedSymbol, IParameterSymbolData
{
    protected WrappedParameterSymbol(ParameterSymbol underlyingSymbol)
        : base(underlyingSymbol)
    {
        PublicSymbol = new ParameterSymbol(this);
    }

    protected new ParameterSymbol UnderlyingSymbol => Unsafe.As<ParameterSymbol>(base.UnderlyingSymbol);

    ValueSymbol IValueSymbolData.PublicSymbol => PublicSymbol;
    public new ParameterSymbol PublicSymbol
    {
        get => Unsafe.As<ParameterSymbol>(base.PublicSymbol);
        private init => base.PublicSymbol = value;
    }

    ValueSymbol IValueSymbolData.OriginalDefinition => OriginalDefinition;
    public new ParameterSymbol OriginalDefinition => GetOriginalDefinition();

    protected abstract override ParameterSymbol GetOriginalDefinition();

    public virtual TypeSymbol Type => UnderlyingSymbol.Type;
    public virtual bool IsMutable => UnderlyingSymbol.IsMutable;

    public virtual int Ordinal => UnderlyingSymbol.Ordinal;
    public virtual bool HasDefaultValue => UnderlyingSymbol.HasDefaultValue;
    public virtual ParameterDefault? DefaultValue => UnderlyingSymbol.DefaultValue;
    public virtual FunctionSymbol? ContainingFunction => UnderlyingSymbol.ContainingFunction;
    public virtual PropertySymbol? ContainingProperty => UnderlyingSymbol.ContainingProperty;
}
