// @file ConstantParameterDefinition.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Reflection.Metadata;
using Prism.Metadata.Builders;
using Riok.Mapperly.Abstractions;
using Riok.Mapperly.Abstractions.ReferenceHandling;

namespace Prism.Metadata.Symbols;

public sealed partial class ConstantParameterDefinition : GenericParameterDefinition
{
    internal ConstantParameterDefinition(
        ConstantParameterHandle handle,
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
    private ConstantParameterDefinition(ConstantParameterHandle handle, string name, int ordinal)
        : base(name, ordinal)
    {
        Handle = handle;
    }

    public new ConstantParameterHandle Handle { get; }

    protected override GenericParameterHandle GetHandle() => Handle;

    [Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target, UseReferenceHandling = true)]
    [UseStaticMapper(typeof(CustomAttributeDefinition.Mapper))]
    [UseStaticMapper(typeof(GenericParameterDefinition.Mapper))]
    internal static new partial class Mapper
    {
        public static partial ConstantParameterDefinition Map(
            ConstantParameterDefinitionBuilder builder,
            [ReferenceHandler] IReferenceHandler referenceHandler
        );
    }
}
