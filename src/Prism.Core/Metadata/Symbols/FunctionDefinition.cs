// @file FunctionDefinition.cs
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
using ZLinq;

namespace Prism.Metadata.Symbols;

public readonly union FunctionDescriptor(FunctionDefinition, FunctionReference)
{
    public FunctionDescriptorHandle Handle
    {
        get
        {
            return this switch
            {
                FunctionDefinition def => def.Handle,
                FunctionReference @ref => @ref.Handle,
            };
        }
    }
}

public sealed partial class FunctionDefinition : IAttributeHolderDefinition, IGenericContainerDefinition
{
    private TypeDescriptor _lazyReceiverType;
    private TypeDescriptor _lazyLoweredReceiverType;
    private PublicationOnlyValue<PropertyDefinition?> _lazyAssociatedSymbol;
    private PublicationOnlyValue<MetadataStatement?> _body;
    public FunctionHandle Handle { get; }
    private readonly MetadataReader? _reader;

    internal FunctionDefinition(
        FunctionHandle handle,
        FunctionAttributes attributes,
        string name,
        MemberContainerDefHandle parent,
        TypeHandle returnType,
        TypeHandle receiverType,
        TypeHandle loweredReceiverType,
        MetadataReader reader
    )
    {
        Handle = handle;
        _reader = reader;
        Attributes = attributes;
        Name = name;
        ParentHandle = parent;
        ReturnTypeHandle = returnType;
        ReceiverTypeHandle = receiverType;
        LoweredReceiverTypeHandle = loweredReceiverType;
    }

    [MapperConstructor]
    private FunctionDefinition(
        FunctionHandle handle,
        FunctionAttributes attributes,
        string name,
        TypeDescriptor returnType,
        TypeDescriptor? receiverType,
        TypeDescriptor? loweredReceiverType
    )
    {
        Handle = handle;
        Attributes = attributes;
        Name = name;
        ReturnType = returnType;
        ReceiverType = receiverType;
        LoweredReceiverType = loweredReceiverType;
    }

    internal FunctionAttributes Attributes { get; }

    public Accessibility Accessibility => Attributes.Accessibility;

    public bool IsExtern => Attributes.IsExtern;

    public bool IsFileLocal => Attributes.IsFileLocal;

    public FunctionKind Kind => Attributes.Kind;

    public bool IsDefaultDefined => Attributes.IsDefaultDefined;

    public string Name { get; }

    public ReceiverQualifier ReceiverQualifier => Attributes.ReceiverQualifier;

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

    public TypeHandle ReturnTypeHandle { get; }
    public TypeDescriptor ReturnType
    {
        get { return LazyComputation.LazyComputeUnion(ref field, this, static @this =>
            {
                Debug.Assert(@this._reader is not null);
                return @this._reader.GetTypeDescriptor(@this.ReturnTypeHandle);
            }); }
    }

    public TypeHandle ReceiverTypeHandle { get; private init; }

    public TypeDescriptor? ReceiverType
    {
        get
        {
            if (ReceiverTypeHandle.IsNone)
                return null;

            return LazyComputation.LazyComputeUnion(ref _lazyReceiverType, this, static @this =>
            {
                Debug.Assert(@this._reader is not null);
                return @this._reader.GetTypeDescriptor(@this.ReceiverTypeHandle);
            });
        }
        private init
        {
            if (value is { } type)
            {
                _lazyReceiverType = type;
            }
            else
            {
                ReceiverTypeHandle = TypeHandle.None;
            }
        }
    }

    public TypeHandle LoweredReceiverTypeHandle { get; private init; }

    public TypeDescriptor? LoweredReceiverType
    {
        get
        {
            if (LoweredReceiverTypeHandle.IsNone)
                return null;

            return LazyComputation.LazyComputeUnion(ref _lazyLoweredReceiverType, this, static @this =>
            {
                Debug.Assert(@this._reader is not null);
                return @this._reader.GetTypeDescriptor(@this.LoweredReceiverTypeHandle);
            });
        }
        private init
        {
            if (value is { } type)
            {
                _lazyLoweredReceiverType = type;
            }
            else
            {
                LoweredReceiverTypeHandle = TypeHandle.None;
            }
        }
    }

    public ImmutableArray<ParameterDefinition> Parameters
    {
        get
        {
            if (!field.IsDefault)
                return field;

            Debug.Assert(_reader is not null);
            var mappings = _reader.ParametersByParent.GetValueOrDefault(Handle, []);
            ImmutableInterlocked.InterlockedInitialize(ref field, [.. mappings.Select(_reader.GetParameter)]);
            return field;
        }
        private set;
    }

    public ImmutableArray<GenericParameterDefinition> GenericParameters
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this =>
            {
                Debug.Assert(@this._reader is not null);

                var typeParameters = @this._reader.TypeParametersByParent.GetValueOrDefault(@this.Handle, []);
                var constantParameters = @this._reader.ConstantParametersByParent.GetValueOrDefault(@this.Handle, []);

                return typeParameters
                    .AsValueEnumerable()
                    .Select(GenericParameterDefinition (t) => @this._reader.GetTypeParameter(t))
                    .Concat(
                        constantParameters
                            .AsValueEnumerable()
                            .Select(GenericParameterDefinition (t) => @this._reader.GetConstantParameter(t))
                    )
                    .OrderBy(d => d.Ordinal)
                    .ToImmutableArray();
            }); }
        private set;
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

    public MetadataStatement? Body
    {
        get { return _body.GetOrInitialize(this, static @this =>
            {
                Debug.Assert(@this._reader is not null);
                var handle = @this._reader.FunctionBodyMapping[@this.Handle];
                return @this._reader.GetStatementBody(handle);
            }); }
        private set => _body = new PublicationOnlyValue<MetadataStatement?>(value);
    }

    [Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target, UseReferenceHandling = true)]
    [UseStaticMapper(typeof(MemberContainerDefinition.Mapper))]
    [UseStaticMapper(typeof(TypeDefinition.Mapper))]
    [UseStaticMapper(typeof(DescriptorMapper))]
    [UseStaticMapper(typeof(ParameterDefinition.Mapper))]
    [UseStaticMapper(typeof(GenericParameterDefinition.Mapper))]
    [UseStaticMapper(typeof(CustomAttributeDefinition.Mapper))]
    [UseStaticMapper(typeof(PropertyDefinition.Mapper))]
    [UseStaticMapper(typeof(MetadataBuilderMapper))]
    internal static partial class Mapper
    {
        [MapperIgnoreTarget(nameof(ReceiverTypeHandle))]
        [MapperIgnoreTarget(nameof(LoweredReceiverTypeHandle))]
        [MapperIgnoreTarget(nameof(ParentHandle))]
        [MapperIgnoreTarget(nameof(_lazyReceiverType))]
        [MapperIgnoreTarget(nameof(_lazyLoweredReceiverType))]
        [MapperIgnoreTarget(nameof(_lazyAssociatedSymbol))]
        [MapperIgnoreTarget(nameof(_body))]
        public static partial FunctionDefinition ToDefinition(
            FunctionDefinitionBuilder builder,
            [ReferenceHandler] IReferenceHandler handler
        );
    }
}
