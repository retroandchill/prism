// @file ParameterDefinition.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Diagnostics;
using Prism.Metadata.Builders;
using Prism.Metadata.Serialization;
using Prism.Utils;
using Riok.Mapperly.Abstractions;
using Riok.Mapperly.Abstractions.ReferenceHandling;
using ConstantValue = Prism.Semantic.Constants.ConstantValue;

namespace Prism.Metadata.Symbols;

public closed record ParameterDefaultDefinition;

public sealed record ConstantParameterDefaultDefinition(ConstantValue Value) : ParameterDefaultDefinition;

public readonly union ParameterOwner(TypeDefinition, FunctionDefinition, PropertyDefinition)
{
    public ParameterOwnerHandle Handle
    {
        get
        {
            return this switch
            {
                TypeDefinition def => def.Handle,
                FunctionDefinition def => def.Handle,
                PropertyDefinition def => def.Handle,
            };
        }
    }
}

public sealed partial class ParameterDefinition : IAttributeHolderDefinition
{
    public ParameterHandle Handle { get; }
    private readonly TypeHandle _type;
    private readonly MetadataReader? _reader;

    internal ParameterDefinition(
        ParameterHandle handle,
        ParameterAttributes attributes,
        string name,
        ParameterOwnerHandle parent,
        TypeHandle type,
        int ordinal,
        ParameterDefaultHandle defaultValue,
        MetadataReader reader
    )
    {
        Handle = handle;
        _type = type;
        _reader = reader;
        Attributes = attributes;
        Name = name;
        Ordinal = ordinal;
        ParentHandle = parent;
        DefaultValueHandle = defaultValue;
    }

    [MapperConstructor]
    private ParameterDefinition(
        ParameterHandle handle,
        ParameterAttributes attributes,
        string name,
        TypeDescriptor type,
        int ordinal,
        ParameterDefaultDefinition? defaultValue
    )
    {
        Handle = handle;
        Type = type;
        Attributes = attributes;
        Name = name;
        Ordinal = ordinal;
        DefaultValue = defaultValue;
    }

    internal ParameterAttributes Attributes { get; }

    public string Name { get; }

    public int Ordinal { get; }

    public ParameterOwnerHandle ParentHandle { get; private set; }

    public ParameterOwner Parent
    {
        get { return LazyComputation.LazyComputeUnion(ref field, this, static @this =>
            {
                Debug.Assert(@this._reader is not null);
                return @this._reader.GetFunctionOrAttribute(@this.ParentHandle);
            }); }
        private set
        {
            field = value;
            ParentHandle = value.Handle;
        }
    }

    public TypeDescriptor Type
    {
        get { return LazyComputation.LazyComputeUnion(ref field, this, static @this =>
            {
                Debug.Assert(@this._reader is not null);
                return @this._reader.GetTypeDescriptor(@this._type);
            }); }
    }

    public ParameterDefaultHandle DefaultValueHandle { get; }
    public ParameterDefaultDefinition? DefaultValue
    {
        get
        {
            if (field is not null)
                return field;

            if (DefaultValueHandle.IsNone)
                return null;

            Debug.Assert(_reader is not null);
            var value = DefaultValueHandle switch
            {
                StringHandle or BlobHandle or InlineConstHandle => new ConstantParameterDefaultDefinition(
                    _reader.GetConstant((ConstantHandle)DefaultValueHandle)
                ),
            };

            Interlocked.CompareExchange(ref field, value, null);
            return field;
        }
    }

    public ImmutableArray<CustomAttributeDefinition> CustomAttributes
    {
        get
        {
            if (!field.IsDefault)
                return field;

            Debug.Assert(_reader is not null);
            var mappings = _reader.CustomAttributesByMember.GetValueOrDefault(Handle, []);
            ImmutableInterlocked.InterlockedInitialize(ref field, [.. mappings.Select(_reader.GetCustomAttribute)]);
            return field;
        }
        private set;
    }

    [Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target, UseReferenceHandling = true)]
    [UseStaticMapper(typeof(Symbols.MemberContainerDefinition.Mapper))]
    [UseStaticMapper(typeof(TypeDefinition.Mapper))]
    [UseStaticMapper(typeof(DescriptorMapper))]
    [UseStaticMapper(typeof(Symbols.FunctionDefinition.Mapper))]
    [UseStaticMapper(typeof(Symbols.CustomAttributeDefinition.Mapper))]
    internal static partial class Mapper
    {
        [MapperIgnoreTarget(nameof(ParentHandle))]
        public static partial ParameterDefinition ToDefinition(
            ParameterDefinitionBuilder builder,
            [ReferenceHandler] IReferenceHandler handler
        );

        private static ParameterOwner ToDefinition(
            ParameterOwnerBuilder builder,
            [ReferenceHandler] IReferenceHandler handler
        )
        {
            return builder switch
            {
                FunctionDefinitionBuilder b => b.ToDefinition(handler),
                TypeDefinitionBuilder b => b.ToDefinition(handler),
                PropertyDefinitionBuilder b => b.ToDefinition(handler),
            };
        }
    }
}
