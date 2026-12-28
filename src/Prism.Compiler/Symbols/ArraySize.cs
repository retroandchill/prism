// @file ArraySize.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Runtime.CompilerServices;
using Cysharp.Text;
using Prism.Configuration;
using Prism.Semantic;
using Prism.Semantic.Constants;

namespace Prism.Symbols;

[Union]
public readonly struct ArraySize : IUnion, IEquatable<ArraySize>, IEqualityOperators<ArraySize, ArraySize, bool>
{
    private enum Kind : byte
    {
        None,
        Resolved,
        Unresolved,
    }

    private readonly Kind _kind;
    private readonly IUnevaluatedExpression? _unresolvedSize;
    private readonly ulong _resolvedSize;

    public ArraySize(IUnevaluatedExpression? unresolvedSize)
    {
        if (unresolvedSize is not null)
        {
            _kind = Kind.Unresolved;
            _unresolvedSize = unresolvedSize;
        }
        else
        {
            _kind = Kind.None;
        }
    }

    public ArraySize(ulong? resolvedSize)
    {
        if (resolvedSize is { } s)
        {
            _kind = Kind.Resolved;
            _resolvedSize = s;
        }
        else
        {
            _kind = Kind.None;
        }
    }

    public object? Value =>
        _kind switch
        {
            Kind.None => null,
            Kind.Resolved => _resolvedSize,
            Kind.Unresolved => _unresolvedSize,
            _ => throw new InvalidOperationException("Unknown kind"),
        };

    public bool HasValue => _kind != Kind.None;

    public bool ContainsGenericParameters => _unresolvedSize?.ContainsGenericParameters ?? false;

    public bool TryGetValue(out ulong value)
    {
        if (_kind == Kind.Resolved)
        {
            value = _resolvedSize;
            return true;
        }

        value = 0;
        return false;
    }

    public bool TryGetValue([NotNullWhen(true)] out IUnevaluatedExpression? value)
    {
        if (_kind == Kind.Unresolved)
        {
            Debug.Assert(_unresolvedSize is not null);
            value = _unresolvedSize;
            return true;
        }

        value = null;
        return false;
    }

    public static explicit operator ArraySize(ConstantExpression expression)
    {
        return expression switch
        {
            ConstantValue v => (ArraySize)v,
            IUnevaluatedExpression e => e,
        };
    }

    public ConstantExpression ToConstantExpression(PointerWidth pointerWidth)
    {
        return this switch
        {
            null => throw new InvalidOperationException("Cannot represent null as an array size"),
            ulong u => ToConstantValue(u, pointerWidth),
            IUnevaluatedExpression e => e,
        };

        static ConstantValue ToConstantValue(ulong value, PointerWidth pointerWidth)
        {
            var integerKind = SpecialType.USize.ToIntegerKind(pointerWidth);
            return IntegerConstant.Create(integerKind, value);
        }
    }

    public static explicit operator ArraySize(ConstantValue value)
    {
        const string errorMessage = "Cannot represent this value as an array size";
        return TryCreate(value) ?? throw new InvalidCastException(errorMessage);
    }

    public static ArraySize? TryCreate(ConstantExpression expression)
    {
        return expression switch
        {
            ConstantValue v => TryCreate(in v),
            IUnevaluatedExpression e => e,
        };
    }

    public static ArraySize? TryCreate(in ConstantValue value)
    {
        return value switch
        {
            IntegerConstant i => i switch
            {
                byte b => b,
                ushort s => s,
                uint u => u,
                ulong l => l,
                _ => null,
            },
            _ => null,
        };
    }

    public override bool Equals(object? obj)
    {
        return obj is ArraySize other && Equals(other);
    }

    public bool Equals(ArraySize other)
    {
        return Equals(other, SymbolCompareKind.ConsiderEverything);
    }

    public bool Equals(ArraySize other, SymbolCompareKind kind)
    {
        return _kind == other._kind
            && _kind switch
            {
                Kind.None => true,
                Kind.Resolved => _resolvedSize == other._resolvedSize,
                Kind.Unresolved => _unresolvedSize!.Equals(other._unresolvedSize, kind),
                _ => throw new InvalidOperationException("Unknown kind"),
            };
    }

    public bool SameAs(ArraySize other)
    {
        return _kind == other._kind
            && _kind switch
            {
                Kind.None => true,
                Kind.Resolved => _resolvedSize == other._resolvedSize,
                Kind.Unresolved => ReferenceEquals(_unresolvedSize, other._unresolvedSize),
                _ => throw new InvalidOperationException("Unknown kind"),
            };
    }

    public override int GetHashCode()
    {
        return GetHashCode(SymbolCompareKind.ConsiderEverything);
    }

    public int GetHashCode(SymbolCompareKind kind)
    {
        return HashCode.Combine(
            _kind,
            _kind switch
            {
                Kind.None => 0,
                Kind.Resolved => _resolvedSize.GetHashCode(),
                Kind.Unresolved => _unresolvedSize!.GetHashCode(kind),
                _ => throw new InvalidOperationException("Unknown kind"),
            }
        );
    }

    public override string ToString()
    {
        return this switch
        {
            IUnevaluatedExpression s => s.ToString(),
            ulong l => l.ToString(),
            null => "",
        };
    }

    public void WriteDisplayString(ref Utf16ValueStringBuilder builder)
    {
        switch (this)
        {
            case null:
                // Do nothing
                break;
            case IUnevaluatedExpression unresolved:
                unresolved.WriteDisplayString(ref builder);
                break;
            case ulong value:
                builder.Append(value);
                break;
        }
    }

    public static bool operator ==(ArraySize left, ArraySize right)
    {
        return left.Equals(right);
    }

    public static bool operator !=(ArraySize left, ArraySize right)
    {
        return !left.Equals(right);
    }
}
