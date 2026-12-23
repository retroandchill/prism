// @file GenericParameterDefinitionBuilder.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;

namespace Prism.Metadata.Builders;

public readonly union GenericContainerDefinitionBuilder(FunctionDefinitionBuilder, TypeDefinitionBuilder)
{
    private IGenericContainerDefinitionBuilder Underlying => Unsafe.As<IGenericContainerDefinitionBuilder>(this);

    public TypeParameterDefinitionBuilder AddTypeParameter(string name)
    {
        return Underlying.AddTypeParameter(name);
    }

    public ConstantParameterDefinitionBuilder AddConstantParameter(string name, TypeDescriptorBuilder type)
    {
        return Underlying.AddConstantParameter(name);
    }
}

public closed class GenericParameterDefinitionBuilder : IAttributeHolderDefinitionBuilder
{
    protected AssemblyDefinitionBuilder Assembly { get; }
    private readonly List<CustomAttributeDefinitionBuilder> _customAttributes = [];

    private protected GenericParameterDefinitionBuilder(
        string name,
        GenericContainerDefinitionBuilder parent,
        int ordinal,
        AssemblyDefinitionBuilder assembly
    )
    {
        Assembly = assembly;
        Name = name;
        Parent = parent;
        Ordinal = ordinal;
    }

    public GenericParameterHandle Handle => GetHandle();

    public string Name { get; }

    public int Ordinal { get; }

    public GenericContainerDefinitionBuilder Parent { get; }

    protected abstract GenericParameterHandle GetHandle();

    public ReadOnlyCollection<CustomAttributeDefinitionBuilder> CustomAttributes => _customAttributes.AsReadOnly();

    public CustomAttributeDefinitionBuilder AddCustomAttribute(TypeDescriptorBuilder type)
    {
        var attribute = Assembly.AddCustomAttribute(type, this);
        _customAttributes.Add(attribute);
        return attribute;
    }
}
