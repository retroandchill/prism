// @file GenericParameterSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace Prism.Symbols;

internal interface IGenericParameterSymbol
{
    FunctionSymbol? ContainingFunction { get; }

    int Ordinal { get; }

    GenericParameterSymbol OriginalDefinition { get; }
}

public readonly union GenericParameterSymbol(TypeParameterSymbol, ConstantParameterSymbol)
    : ISymbolWrapper<GenericParameterSymbol>
{
    public Symbol WrappedSymbol => Unsafe.As<Symbol>(Value);

    private IGenericParameterSymbol Data => Unsafe.As<IGenericParameterSymbol>(WrappedSymbol);

    public int Ordinal => Data.Ordinal;

    public FunctionSymbol? ContainingFunction => Data.ContainingFunction;

    public GenericParameterSymbol OriginalDefinition => Data.OriginalDefinition;

    public static implicit operator Symbol(GenericParameterSymbol symbol) => symbol.WrappedSymbol;

    public static explicit operator TypeParameterSymbol(GenericParameterSymbol symbol)
    {
        return symbol switch
        {
            TypeParameterSymbol typeParameterSymbol => typeParameterSymbol,
            ConstantParameterSymbol => throw new InvalidCastException(),
        };
    }

    public static explicit operator ConstantParameterSymbol(GenericParameterSymbol symbol)
    {
        return symbol switch
        {
            TypeParameterSymbol => throw new InvalidCastException(),
            ConstantParameterSymbol constantParameterSymbol => constantParameterSymbol,
        };
    }

    public static implicit operator GenericArgument(GenericParameterSymbol symbol)
    {
        // Both cases of GenericParameterSymbol work for Generic argument so we can short-circuit the checks
        return Unsafe.As<GenericParameterSymbol, GenericArgument>(ref symbol);
    }

    public override bool Equals(object? obj)
    {
        return obj is GenericParameterSymbol other && Equals(other);
    }

    public bool Equals(GenericParameterSymbol other)
    {
        return Equals(Value, other.Value);
    }

    public override int GetHashCode()
    {
        return Value != null ? Value.GetHashCode() : 0;
    }

    public override string ToString() => WrappedSymbol.ToString();

    public static bool operator ==(GenericParameterSymbol left, GenericParameterSymbol right)
    {
        return left.Equals(right);
    }

    public static bool operator !=(GenericParameterSymbol left, GenericParameterSymbol right)
    {
        return !left.Equals(right);
    }
}
