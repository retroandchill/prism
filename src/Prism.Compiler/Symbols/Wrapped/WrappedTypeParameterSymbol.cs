// @file WrappedTypeParameterSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;

namespace Prism.Compiler.Symbols.Wrapped;

internal abstract class WrappedTypeParameterSymbol : WrappedSymbol, ITypeParameterSymbolData
{
    protected WrappedTypeParameterSymbol(TypeParameterSymbol underlyingSymbol)
        : base(underlyingSymbol)
    {
        PublicSymbol = new TypeParameterSymbol(this);
    }

    protected new TypeParameterSymbol UnderlyingSymbol => Unsafe.As<TypeParameterSymbol>(base.UnderlyingSymbol);

    TypeSymbol ITypeSymbolData.PublicSymbol => PublicSymbol;
    GenericParameterSymbol IGenericParameterSymbolData.PublicSymbol => PublicSymbol;

    public new TypeParameterSymbol PublicSymbol
    {
        get => Unsafe.As<TypeParameterSymbol>(base.PublicSymbol);
        private init => base.PublicSymbol = value;
    }

    GenericParameterSymbol IGenericParameterSymbolData.OriginalDefinition => OriginalDefinition;
    public virtual ImmutableArray<TypeSymbol> ConstraintTypes => UnderlyingSymbol.ConstraintTypes;

    TypeSymbol ITypeSymbolData.OriginalDefinition => OriginalDefinition;
    public new TypeParameterSymbol OriginalDefinition => GetOriginalDefinition();

    protected abstract override TypeParameterSymbol GetOriginalDefinition();

    public virtual int Ordinal => UnderlyingSymbol.Ordinal;

    public virtual FunctionSymbol? ContainingFunction => ContainingSymbol as FunctionSymbol;

    public virtual TypeSizeKind SizeKind => UnderlyingSymbol.SizeKind;
    public virtual bool IsDefaultConstructible => UnderlyingSymbol.IsDefaultConstructible;
    public virtual SpecialOperationKind DestructorKind => UnderlyingSymbol.DestructorKind;
}
