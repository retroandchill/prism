// @file VariableDefinition.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Diagnostics;
using Prism.Metadata.BoundTree;
using Prism.Metadata.BoundTree.Builders;
using Prism.Metadata.Builders;
using Prism.Metadata.Serialization;
using Prism.Utils;
using Riok.Mapperly.Abstractions;
using Riok.Mapperly.Abstractions.ReferenceHandling;
using ConstantValue = Prism.Constants.ConstantValue;

namespace Prism.Metadata.Symbols;

public readonly union FieldOrPropertyDescriptor(
    VariableDefinition,
    VariableReference,
    PropertyDefinition,
    PropertyReference
)
{
    public FieldOrPropertyDescriptorHandle Handle
    {
        get
        {
            return this switch
            {
                VariableDefinition def => def.Handle,
                VariableReference @ref => @ref.Handle,
                PropertyDefinition def => def.Handle,
                PropertyReference @ref => @ref.Handle,
            };
        }
    }
}

public readonly union VariableDescriptor(VariableDefinition, VariableReference, LocalVariableDefinition)
{
    public VariableDescriptorHandle Handle
    {
        get
        {
            return this switch
            {
                VariableDefinition def => def.Handle,
                VariableReference @ref => @ref.Handle,
                LocalVariableDefinition local => local.Handle,
            };
        }
    }
}

public sealed partial class VariableDefinition : IAttributeHolderDefinition
{
    public string Name { get; }
    private PublicationOnlyValue<ConstantValue?> _constantValue;
    private PublicationOnlyValue<PropertyDefinition?> _lazyAssociatedSymbol;
    public VariableHandle Handle { get; }
    private readonly TypeHandle _type;
    private readonly ConstantHandle _constantHandle;
    private readonly MetadataReader? _reader;
    private PublicationOnlyValue<MetadataExpression?> _initializer;

    internal VariableDefinition(
        VariableHandle handle,
        VariableAttributes attributes,
        string name,
        int ordinal,
        MemberContainerDefHandle parent,
        TypeHandle type,
        ConstantHandle constantValue,
        MetadataReader reader
    )
    {
        Handle = handle;
        _type = type;
        _constantHandle = constantValue;
        _reader = reader;
        Name = name;
        Ordinal = ordinal;
        Attributes = attributes;
        ParentHandle = parent;
    }

    [MapperConstructor]
    internal VariableDefinition(
        VariableHandle handle,
        VariableAttributes attributes,
        string name,
        int ordinal,
        TypeDescriptor type,
        ConstantValue? constantValue
    )
    {
        Handle = handle;
        Name = name;
        Ordinal = ordinal;
        Attributes = attributes;
        Type = type;
        _constantValue = PublicationOnlyValue.Create(constantValue);
    }

    internal VariableAttributes Attributes { get; }

    public VariableKind Kind => Attributes.Kind;

    public DeclaredVisibility Visibility => Attributes.Visibility;

    public bool IsFileLocal => Attributes.IsFileLocal;

    public int Ordinal { get; }

    public MemberContainerDefHandle ParentHandle { get; private set; }

    public MemberContainerDefinition Parent
    {
        get
        {
            if (field is not null)
                return field;

            Debug.Assert(_reader is not null);
            Interlocked.CompareExchange(ref field, _reader.GetMemberContainerDef(ParentHandle), null);
            return field;
        }
        private set
        {
            field = value;
            ParentHandle = value.Handle;
        }
    }

    public TypeDescriptor Type
    {
        get
        {
            if (field.Value is not null)
                return field;

            Debug.Assert(_reader is not null);
            UnionInterlocked.Initialize(ref field, _reader.GetTypeDescriptor(_type));
            return field;
        }
    }

    public ConstantValue? ConstantValue
    {
        get { return _constantValue.GetOrInitialize(this, static @this =>
            {
                Debug.Assert(@this._reader is not null);
                return !@this._constantHandle.IsNone
                    ? @this._reader.GetConstant(@this._constantHandle)
                    : (ConstantValue?)null;
            }); }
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

    public MetadataExpression? Initializer
    {
        get { return _initializer.GetOrInitialize(this, static @this =>
            {
                Debug.Assert(@this._reader is not null);
                var handle = @this._reader.VariableInitializerMapping[@this.Handle];
                return @this._reader.GetLooseExpression(handle);
            }); }
        private set => _initializer = PublicationOnlyValue.Create(value);
    }

    public PropertyDefinition? AssociatedSymbol
    {
        get { return _lazyAssociatedSymbol.GetOrInitialize(this, static (@this) =>
            {
                Debug.Assert(@this._reader is not null);
                var association = @this._reader.ReversePropertyAssociations.GetValueOrDefault(@this.Handle);
                return !association.IsNone ? @this._reader.GetProperty(association) : null;
            }); }
        private set => _lazyAssociatedSymbol = new PublicationOnlyValue<PropertyDefinition?>(value);
    }

    [Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target, UseReferenceHandling = true)]
    [UseStaticMapper(typeof(MemberContainerDefinition.Mapper))]
    [UseStaticMapper(typeof(TypeDefinition.Mapper))]
    [UseStaticMapper(typeof(DescriptorMapper))]
    [UseStaticMapper(typeof(MetadataBuilderMapper))]
    [UseStaticMapper(typeof(CustomAttributeDefinition.Mapper))]
    [UseStaticMapper(typeof(PropertyDefinition.Mapper))]
    internal static partial class Mapper
    {
        [MapperIgnoreTarget(nameof(_lazyAssociatedSymbol))]
        [MapperIgnoreTarget(nameof(_constantValue))]
        [MapperIgnoreTarget(nameof(_initializer))]
        [MapperIgnoreTarget(nameof(ParentHandle))]
        public static partial VariableDefinition ToDefinition(
            VariableDefinitionBuilder builder,
            [ReferenceHandler] IReferenceHandler handler
        );
    }
}
