// @file WrappedVariableSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using Prism.BoundTree;
using Prism.BoundTree.Symbols;
using Prism.Constants;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;

namespace Prism.Compiler.Symbols.Wrapped;

internal abstract class WrappedVariableSymbol : WrappedSymbol, IBoundVariableSymbolData
{
    private readonly VariableSymbol _underlyingSymbol;

    protected WrappedVariableSymbol(VariableSymbol underlyingSymbol)
        : base(underlyingSymbol)
    {
        _underlyingSymbol = underlyingSymbol;
        PublicSymbol = new VariableSymbol(this);
    }

    protected new VariableSymbol UnderlyingSymbol => Unsafe.As<VariableSymbol>(base.UnderlyingSymbol);

    ValueSymbol IValueSymbolData.PublicSymbol => PublicSymbol;
    public new VariableSymbol PublicSymbol
    {
        get => Unsafe.As<VariableSymbol>(base.PublicSymbol);
        private init => base.PublicSymbol = _underlyingSymbol;
    }

    ValueSymbol IValueSymbolData.OriginalDefinition => OriginalDefinition;
    public new VariableSymbol OriginalDefinition => GetOriginalDefinition();

    protected abstract override VariableSymbol GetOriginalDefinition();

    public virtual TypeSymbol Type => UnderlyingSymbol.Type;
    public virtual bool IsMutable => UnderlyingSymbol.IsMutable;

    public virtual VariableKind Kind => UnderlyingSymbol.Kind;
    public virtual bool HasInitializer => UnderlyingSymbol.HasInitializer;
    public virtual ConstantValue? ConstantValue => UnderlyingSymbol.ConstantValue;

    public virtual BoundVariableInitializer GetBoundInitializer(CancellationToken cancellationToken = default)
    {
        var original = UnderlyingSymbol.GetBoundInitializer(cancellationToken);
        return new BoundVariableInitializer(PublicSymbol, original.Initializer, original.Diagnostics);
    }
}
