// @file GenericArgument.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using Prism.Constants;

namespace Prism.Semantic.Symbols;

public readonly union GenericArgument(TypeSymbol, ConstantParameterSymbol, ConstantValue)
    : IEquatable<GenericArgument>
{
    public override bool Equals(object? obj)
    {
        return obj is GenericArgument arg && Equals(arg);
    }

    public bool Equals(GenericArgument other)
    {
        return Equals(other, SymbolCompareKind.ConsiderEverything);
    }

    public bool Equals(GenericArgument other, SymbolCompareKind kind)
    {
        return this switch
        {
            // ReSharper disable once ConditionIsAlwaysTrueOrFalse
            null => other is null,
            Symbol symbol => other is Symbol otherSymbol && symbol.Equals(otherSymbol, kind),
            ConstantValue constantValue => other is ConstantValue otherConstant
                && constantValue.Equals(otherConstant),
        };
    }

    public override int GetHashCode()
    {
        return GetHashCode(SymbolCompareKind.ConsiderEverything);
    }

    public int GetHashCode(SymbolCompareKind kind)
    {
        return this switch
        {
            null => 0,
            Symbol symbol => symbol.GetHashCode(kind),
            ConstantValue constantValue => constantValue.GetHashCode(),
        };
    }

    public static bool operator ==(GenericArgument left, GenericArgument right)
    {
        return left.Equals(right);
    }

    public static bool operator !=(GenericArgument left, GenericArgument right)
    {
        return !left.Equals(right);
    }
}
