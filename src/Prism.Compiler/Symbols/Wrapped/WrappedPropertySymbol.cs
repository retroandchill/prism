// @file WrappedPropertySymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;

namespace Prism.Compiler.Symbols.Wrapped;

internal abstract class WrappedPropertySymbol : WrappedSymbol, IPropertySymbolData
{
    protected WrappedPropertySymbol(PropertySymbol underlyingSymbol)
        : base(underlyingSymbol)
    {
        PublicSymbol = new PropertySymbol(this);
    }

    protected new PropertySymbol UnderlyingSymbol => Unsafe.As<PropertySymbol>(base.UnderlyingSymbol);

    public new PropertySymbol PublicSymbol
    {
        get => Unsafe.As<PropertySymbol>(base.PublicSymbol);
        private init => base.PublicSymbol = value;
    }
    ValueSymbol IValueSymbolData.PublicSymbol => PublicSymbol;

    public new PropertySymbol OriginalDefinition => GetOriginalDefinition();
    ValueSymbol IValueSymbolData.OriginalDefinition => OriginalDefinition;

    protected abstract override PropertySymbol GetOriginalDefinition();

    public virtual TypeSymbol Type => UnderlyingSymbol.Type;
    public virtual bool IsMutable => UnderlyingSymbol.IsMutable;
    public virtual bool IsStatic => UnderlyingSymbol.IsStatic;
    public virtual bool IsReadOnly => UnderlyingSymbol.IsReadOnly;
    public virtual bool IsWriteOnly => UnderlyingSymbol.IsWriteOnly;
    public virtual bool IsIndexer => UnderlyingSymbol.IsIndexer;
    public abstract ImmutableArray<ParameterSymbol> Parameters { get; }
    public abstract ImmutableArray<FunctionSymbol> GetMethods { get; }
    public abstract FunctionSymbol? SetMethod { get; }
    public abstract VariableSymbol? BackingField { get; }
    public virtual bool HasInitializer => UnderlyingSymbol.HasInitializer;
}
