// @file TypeParameterDefinition.cs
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

namespace Prism.Metadata.Symbols;

public sealed partial class TypeParameterDefinition : GenericParameterDefinition
{
    internal TypeParameterDefinition(
        TypeParameterHandle handle,
        TypeParameterAttributes attributes,
        string name,
        int ordinal,
        GenericContainerDefHandle parent,
        MetadataReader reader
    )
        : base(name, ordinal, parent, reader)
    {
        Handle = handle;
        Attributes = attributes;
    }

    [MapperConstructor]
    private TypeParameterDefinition(
        TypeParameterHandle handle,
        TypeParameterAttributes attributes,
        string name,
        int ordinal
    )
        : base(name, ordinal)
    {
        Handle = handle;
        Attributes = attributes;
    }

    public new TypeParameterHandle Handle { get; }

    internal TypeParameterAttributes Attributes { get; }

    public ImmutableArray<TypeDescriptor> ConstraintTypes
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this =>
            {
                Debug.Assert(@this.MetadataReader is not null);
                return
                [
                    .. @this
                        .MetadataReader.TypeParameterConstraints.GetValueOrDefault(@this.Handle, [])
                        .Select(y => @this.MetadataReader.GetTypeDescriptor(y)),
                ];
            }); }
        private set;
    }

    protected override GenericParameterHandle GetHandle() => Handle;

    [Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target, UseReferenceHandling = true)]
    [UseStaticMapper(typeof(CustomAttributeDefinition.Mapper))]
    [UseStaticMapper(typeof(GenericParameterDefinition.Mapper))]
    [UseStaticMapper(typeof(DescriptorMapper))]
    internal static new partial class Mapper
    {
        public static partial TypeParameterDefinition Map(
            TypeParameterDefinitionBuilder builder,
            [ReferenceHandler] IReferenceHandler referenceHandler
        );
    }
}
