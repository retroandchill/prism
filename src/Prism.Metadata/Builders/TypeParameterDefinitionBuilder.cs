// @file TypeParameterDefinitionBuilder.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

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

    protected override GenericParameterHandle GetHandle() => Handle;
}
