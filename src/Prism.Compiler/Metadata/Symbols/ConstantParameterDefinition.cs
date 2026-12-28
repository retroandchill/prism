// @file ConstantParameterDefinition.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using Prism.Metadata.Builders;
using Prism.Metadata.Serialization;
using Prism.Utils;
using Riok.Mapperly.Abstractions;
using Riok.Mapperly.Abstractions.ReferenceHandling;

namespace Prism.Metadata.Symbols;

public sealed partial class ConstantParameterDefinition : GenericParameterDefinition
{
    private readonly TypeHandle _typeHandle;

    internal ConstantParameterDefinition(
        ConstantParameterHandle handle,
        string name,
        TypeHandle type,
        int ordinal,
        GenericContainerDefHandle parent,
        MetadataReader reader
    )
        : base(name, ordinal, parent, reader)
    {
        Handle = handle;
        _typeHandle = type;
    }

    [MapperConstructor]
    private ConstantParameterDefinition(ConstantParameterHandle handle, string name, int ordinal)
        : base(name, ordinal)
    {
        Handle = handle;
    }

    public new ConstantParameterHandle Handle { get; }

    public TypeDescriptor Type
    {
        get { return LazyComputation.LazyComputeUnion(ref field, this, static @this =>
            {
                Debug.Assert(@this.MetadataReader is not null);
                return @this.MetadataReader.GetTypeDescriptor(@this._typeHandle);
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
        public static partial ConstantParameterDefinition Map(
            ConstantParameterDefinitionBuilder builder,
            [ReferenceHandler] IReferenceHandler referenceHandler
        );
    }
}
