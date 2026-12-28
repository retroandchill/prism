// @file GenericArgument.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using Cysharp.Text;
using ConstantValue = Prism.Semantic.Constants.ConstantValue;

namespace Prism.Symbols;

public readonly union ConstantExpression(ConstantValue, IUnevaluatedExpression) : IEquatable<ConstantExpression>
{
    public override bool Equals(object? obj)
    {
        return obj is ConstantExpression other && Equals(other);
    }

    public bool Equals(ConstantExpression other)
    {
        return Equals(Value, other.Value);
    }

    public override int GetHashCode()
    {
        return Value != null ? Value.GetHashCode() : 0;
    }

    public static bool operator ==(ConstantExpression left, ConstantExpression right)
    {
        return left.Equals(right);
    }

    public static bool operator !=(ConstantExpression left, ConstantExpression right)
    {
        return !left.Equals(right);
    }
}

public readonly union GenericArgument(TypeSymbol, ConstantValue, IUnevaluatedExpression) : IEquatable<GenericArgument>
{
    public bool IsConcrete
    {
        get
        {
            return this switch
            {
                TypeSymbol t => !t.IsOrContainsGenericParameters,
                ConstantValue => true,
                IUnevaluatedExpression e => !e.ContainsGenericParameters,
            };
        }
    }

    public static implicit operator GenericArgument(ConstantExpression expression)
    {
        return Unsafe.As<ConstantExpression, GenericArgument>(ref expression);
    }

    public static explicit operator TypeSymbol(GenericArgument argument)
    {
        return argument switch
        {
            TypeSymbol t => t,
            _ => throw new InvalidCastException(),
        };
    }

    public static explicit operator ConstantExpression(GenericArgument argument)
    {
        return argument switch
        {
            TypeSymbol => throw new InvalidCastException(),
            _ => Unsafe.As<GenericArgument, ConstantExpression>(ref argument),
        };
    }

    public bool TryGetConstantExpression(out ConstantExpression constantExpression)
    {
        if (this is TypeSymbol)
        {
            constantExpression = default;
            return false;
        }

        constantExpression = Unsafe.As<GenericArgument, ConstantExpression>(ref Unsafe.AsRef(in this));
        return true;
    }

    public void WriteDisplayString(ref Utf16ValueStringBuilder builder)
    {
        switch (this)
        {
            case TypeSymbol type:
                type.WriteDisplayString(ref builder);
                break;
            case ConstantValue constantValue:
                builder.Append(constantValue);
                break;
            case IUnevaluatedExpression expr:
                builder.Append(expr);
                break;
        }
    }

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
            ConstantValue constantValue => other is ConstantValue otherConstant && constantValue.Equals(otherConstant),
            IUnevaluatedExpression unevaluatedExpression => other is IUnevaluatedExpression otherUnevaluatedExpression
                && unevaluatedExpression.Equals(otherUnevaluatedExpression),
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
            TypeSymbol symbol => symbol.GetHashCode(kind),
            ConstantValue constantValue => constantValue.GetHashCode(),
            IUnevaluatedExpression unevaluatedExpression => unevaluatedExpression.GetHashCode(kind),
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
