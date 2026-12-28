// @file TypeParameterDefinitionBuilder.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using Prism.Metadata.Symbols;
using Riok.Mapperly.Abstractions.ReferenceHandling;

namespace Prism.Metadata.Builders;

public sealed class TypeParameterDefinitionBuilder : GenericParameterDefinitionBuilder
{
    internal TypeParameterDefinitionBuilder(
        TypeParameterHandle handle,
        string name,
        GenericContainerDefinitionBuilder parent,
        int ordinal,
        AssemblyDefinitionBuilder assembly
    )
        : base(name, parent, ordinal, assembly)
    {
        Handle = handle;
    }

    public new TypeParameterHandle Handle { get; }

    internal TypeParameterAttributes Attributes { get; private set; }

    public List<TypeDescriptorBuilder> ConstraintTypes { get; } = [];

    protected override GenericParameterHandle GetHandle() => Handle;

    public TypeParameterDefinition ToDefinition(IReferenceHandler handler)
    {
        return TypeParameterDefinition.Mapper.Map(this, handler);
    }
}
