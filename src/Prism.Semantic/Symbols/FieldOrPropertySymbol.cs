// @file VariableOrPropertySymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using Prism.Semantic.Symbols.Data;
using Prism.Utils;

namespace Prism.Semantic.Symbols;

public readonly union FieldOrPropertySymbol(VariableSymbol, PropertySymbol) : ISymbolWrapper<FieldOrPropertySymbol>
{
    public ValueSymbol WrappedSymbol => Unsafe.As<ValueSymbol>(Value);
    Symbol ISymbolWrapper<FieldOrPropertySymbol>.WrappedSymbol => WrappedSymbol;

    public static implicit operator ValueSymbol(FieldOrPropertySymbol symbol) => symbol.WrappedSymbol;

    public FieldOrPropertySymbol OriginalDefinition =>
        UnionMarshal.AsUnion<FieldOrPropertySymbol>(WrappedSymbol.OriginalDefinition);

    public TypeSymbol Type => WrappedSymbol.Type;

    public override bool Equals(object? other)
    {
        return other is FieldOrPropertySymbol otherSymbol && Equals(otherSymbol);
    }

    public bool Equals(FieldOrPropertySymbol other)
    {
        return WrappedSymbol.Equals(other.WrappedSymbol);
    }

    public override int GetHashCode()
    {
        return WrappedSymbol.GetHashCode();
    }

    public static bool operator ==(FieldOrPropertySymbol left, FieldOrPropertySymbol right)
    {
        return left.Equals(right);
    }

    public static bool operator !=(FieldOrPropertySymbol left, FieldOrPropertySymbol right)
    {
        return !left.Equals(right);
    }
}
