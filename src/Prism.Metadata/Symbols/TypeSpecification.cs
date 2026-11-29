// @file TypeSpecification.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using Prism.Metadata.BoundTree;
using Prism.Metadata.BoundTree.Builders;
using Prism.Metadata.Serialization;
using Prism.Utils;
using Riok.Mapperly.Abstractions;

namespace Prism.Metadata.Symbols;

public readonly union TypeDescriptor(
    TypeDefinition,
    TypeReference,
    TypeSpecification,
    TypeAlias,
    TypeParameterDefinition
);

public closed class TypeSpecification;

[Union]
public readonly struct ArraySizeSpec : IUnion
{
    private enum Kind : byte
    {
        None,
        Resolved,
        GenericParameter,
        Unresolved,
    }

    private readonly Kind _kind;
    private readonly object? _unresolvedSize;
    private readonly ulong _resolvedSize;

    public ArraySizeSpec(ulong? resolvedSize)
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

    public ArraySizeSpec(ConstantParameterDefinition? unresolvedSize)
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

    public ArraySizeSpec(MetadataExpression? unresolvedSize)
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

    public object? Value =>
        _kind switch
        {
            Kind.None => null,
            Kind.Resolved => _resolvedSize,
            Kind.Unresolved or Kind.GenericParameter => _unresolvedSize,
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

    public bool TryGetValue([NotNullWhen(true)] out ConstantParameterDefinition? value)
    {
        if (_kind == Kind.Unresolved)
        {
            Debug.Assert(_unresolvedSize is not null);
            value = Unsafe.As<ConstantParameterDefinition>(_unresolvedSize);
            return true;
        }

        value = null;
        return false;
    }

    public bool TryGetValue([NotNullWhen(true)] out MetadataExpression? value)
    {
        if (_kind == Kind.Unresolved)
        {
            Debug.Assert(_unresolvedSize is not null);
            value = Unsafe.As<MetadataExpression>(_unresolvedSize);
            return true;
        }

        value = null;
        return false;
    }
}

public sealed class ArrayTypeSpecification : TypeSpecification
{
    private readonly TypeHandle _elementType;
    private readonly ArraySizeData _sizeData;
    private PublicationOnlyValue<ArraySizeSpec> _size;
    private readonly MetadataReader? _reader;

    internal ArrayTypeSpecification(TypeHandle elementType, ArraySizeData size, MetadataReader reader)
    {
        _elementType = elementType;
        _reader = reader;
        _sizeData = size;
    }

    [MapperConstructor]
    internal ArrayTypeSpecification(TypeDescriptor elementType, ArraySizeSpec size)
    {
        ElementType = elementType;
        _size = PublicationOnlyValue.Create(size);
    }

    public TypeDescriptor ElementType
    {
        get
        {
            if (field.Value is not null)
                return field;

            Debug.Assert(_reader is not null);
            UnionInterlocked.Initialize(ref field, _reader.GetTypeDescriptor(_elementType));
            return field;
        }
        private init;
    }

    public ArraySizeSpec Size
    {
        get { return _size.GetOrInitialize(this, static (@this) =>
            {
                Debug.Assert(@this._reader is not null);
                return @this._sizeData switch
                {
                    UnevaluatedConstantExpressionHandle expr => expr switch
                    {
                        ConstantParameterHandle constParam => @this._reader.GetConstantParameter(constParam),
                        LooseExpressionHandle looseExpression => @this._reader.GetLooseExpression(looseExpression),
                    },
                    ulong resolved => resolved,
                    null => default,
                };
            }); }
    }
}

public sealed class ReferenceTypeSpecification : TypeSpecification
{
    private readonly TypeHandle _elementType;
    private readonly MetadataReader? _reader;

    internal ReferenceTypeSpecification(TypeHandle elementType, bool isMutable, MetadataReader reader)
    {
        _elementType = elementType;
        _reader = reader;
        IsMutable = isMutable;
    }

    [MapperConstructor]
    internal ReferenceTypeSpecification(TypeDescriptor elementType, bool isMutable)
    {
        ElementType = elementType;
        IsMutable = isMutable;
    }

    public TypeDescriptor ElementType
    {
        get
        {
            if (field.Value is not null)
                return field;

            Debug.Assert(_reader is not null);
            UnionInterlocked.Initialize(ref field, _reader.GetTypeDescriptor(_elementType));
            return field;
        }
        private init;
    }

    public bool IsMutable { get; }
}

public sealed class NullableTypeSpecification : TypeSpecification
{
    private readonly TypeHandle _elementType;
    private readonly MetadataReader? _reader;

    internal NullableTypeSpecification(TypeHandle elementType, MetadataReader reader)
    {
        _elementType = elementType;
        _reader = reader;
    }

    [MapperConstructor]
    internal NullableTypeSpecification(TypeDescriptor elementType)
    {
        ElementType = elementType;
    }

    public TypeDescriptor ElementType
    {
        get
        {
            if (field.Value is not null)
                return field;

            Debug.Assert(_reader is not null);
            UnionInterlocked.Initialize(ref field, _reader.GetTypeDescriptor(_elementType));
            return field;
        }
        private init;
    }
}
