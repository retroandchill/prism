// @file TypeSpecBuilder.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace Prism.Metadata.Builders;

public closed class TypeSpecBuilder;

[Union]
public readonly struct ArraySizeSpecBuilder : IUnion
{
    private enum Kind : byte
    {
        None,
        Resolved,
        Unresolved,
    }

    private readonly Kind _kind;
    private readonly ConstantParameterDefinitionBuilder? _unresolvedSize;
    private readonly ulong _resolvedSize;

    public ArraySizeSpecBuilder(ConstantParameterDefinitionBuilder? unresolvedSize)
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

    public object? Value =>
        _kind switch
        {
            Kind.None => null,
            Kind.Resolved => _resolvedSize,
            Kind.Unresolved => _unresolvedSize,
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
        if (_kind == Kind.Unresolved)
        {
            Debug.Assert(_unresolvedSize is not null);
            value = _unresolvedSize;
            return true;
        }

        value = null;
        return false;
    }
}

public sealed class ArrayTypeBuilder : TypeSpecBuilder
{
    public TypeDescriptorBuilder ElementType { get; }

    public ulong? Size { get; }

    internal ArrayTypeBuilder(TypeDescriptorBuilder elementType, ulong? size)
    {
        ElementType = elementType;
        Size = size;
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
