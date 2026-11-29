// @file TypeSpecBuilder.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using Prism.Metadata.BoundTree.Builders;

namespace Prism.Metadata.Builders;

public closed class TypeSpecBuilder;

[Union]
public readonly struct ArraySizeSpecBuilder : IUnion
{
    private enum Kind : byte
    {
        None,
        Resolved,
        GenericParameter,
        Expression,
    }

    private readonly Kind _kind;
    private readonly object? _unresolvedSize;
    private readonly ulong _resolvedSize;

    public ArraySizeSpecBuilder(ulong? resolvedSize)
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

    public ArraySizeSpecBuilder(ConstantParameterDefinitionBuilder? unresolvedSize)
    {
        if (unresolvedSize is not null)
        {
            _kind = Kind.GenericParameter;
            _unresolvedSize = unresolvedSize;
        }
        else
        {
            _kind = Kind.None;
        }
    }

    public ArraySizeSpecBuilder(MetadataExpressionBuilder? unresolvedSize)
    {
        if (unresolvedSize is not null)
        {
            _kind = Kind.Expression;
            _unresolvedSize = unresolvedSize;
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
            Kind.Expression or Kind.GenericParameter => _unresolvedSize,
            _ => throw new InvalidOperationException("Unknown kind"),
        };

    public bool HasValue => _kind != Kind.None;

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

    public bool TryGetValue([NotNullWhen(true)] out ConstantParameterDefinitionBuilder? value)
    {
        if (_kind == Kind.GenericParameter)
        {
            Debug.Assert(_unresolvedSize is not null);
            value = Unsafe.As<ConstantParameterDefinitionBuilder>(_unresolvedSize);
            return true;
        }

        value = null;
        return false;
    }

    public bool TryGetValue([NotNullWhen(true)] out MetadataExpressionBuilder? value)
    {
        if (_kind == Kind.Expression)
        {
            Debug.Assert(_unresolvedSize is not null);
            value = Unsafe.As<MetadataExpressionBuilder>(_unresolvedSize);
            return true;
        }

        value = null;
        return false;
    }
}

public sealed class ArrayTypeBuilder : TypeSpecBuilder
{
    public TypeDescriptorBuilder ElementType { get; }

    public ArraySizeSpecBuilder Size { get; set; }

    internal ArrayTypeBuilder(TypeDescriptorBuilder elementType)
    {
        ElementType = elementType;
    }
}

public sealed class ReferenceTypeBuilder : TypeSpecBuilder
{
    public TypeDescriptorBuilder ElementType { get; }

    public bool IsMutable { get; }

    internal ReferenceTypeBuilder(TypeDescriptorBuilder elementType, bool isMutable)
    {
        ElementType = elementType;
        IsMutable = isMutable;
    }
}

public sealed class NullableTypeBuilder : TypeSpecBuilder
{
    public TypeDescriptorBuilder ElementType { get; }

    internal NullableTypeBuilder(TypeDescriptorBuilder elementType)
    {
        ElementType = elementType;
    }
}
