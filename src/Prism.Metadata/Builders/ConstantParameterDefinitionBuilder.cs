// @file ConstantParameterDefinitionBuilder.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using Prism.Metadata.Symbols;
using Riok.Mapperly.Abstractions.ReferenceHandling;

namespace Prism.Metadata.Builders;

public sealed class ConstantParameterDefinitionBuilder : GenericParameterDefinitionBuilder
{
    internal ConstantParameterDefinitionBuilder(
        ConstantParameterHandle handle,
        string name,
        TypeDescriptorBuilder type,
        GenericContainerDefinitionBuilder parent,
        int ordinal,
        AssemblyDefinitionBuilder assembly
    )
        : base(name, parent, ordinal, assembly)
    {
        Handle = handle;
        Type = type;
    }

    public new ConstantParameterHandle Handle { get; }

    public TypeDescriptorBuilder Type { get; }

    protected override GenericParameterHandle GetHandle() => Handle;

    public ConstantParameterDefinition ToDefinition(IReferenceHandler handler)
    {
        return ConstantParameterDefinition.Mapper.Map(this, handler);
    }
}
