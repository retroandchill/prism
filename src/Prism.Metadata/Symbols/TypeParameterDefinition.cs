// @file TypeParameterDefinition.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using Prism.Metadata.Builders;
using Prism.Metadata.Serialization;
using Riok.Mapperly.Abstractions;
using Riok.Mapperly.Abstractions.ReferenceHandling;

namespace Prism.Metadata.Symbols;

public sealed partial class TypeParameterDefinition : GenericParameterDefinition
{
    internal TypeParameterDefinition(
        TypeParameterHandle handle,
        string name,
        int ordinal,
        GenericContainerDefHandle parent,
        MetadataReader reader
    )
        : base(name, ordinal, parent, reader)
    {
        Handle = handle;
    }

    [MapperConstructor]
    private TypeParameterDefinition(TypeParameterHandle handle, string name, int ordinal)
        : base(name, ordinal)
    {
        Handle = handle;
    }

    public new TypeParameterHandle Handle { get; }

    protected override GenericParameterHandle GetHandle() => Handle;

    [Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target, UseReferenceHandling = true)]
    [UseStaticMapper(typeof(CustomAttributeDefinition.Mapper))]
    [UseStaticMapper(typeof(GenericParameterDefinition.Mapper))]
    internal static new partial class Mapper
    {
        public static partial TypeParameterDefinition Map(
            TypeParameterDefinitionBuilder builder,
            [ReferenceHandler] IReferenceHandler referenceHandler
        );
    }
}
