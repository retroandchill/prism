// @file TypeDefinitionBuilder.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.ObjectModel;
using Prism.Metadata.Symbols;
using Prism.Utils;
using Riok.Mapperly.Abstractions.ReferenceHandling;

namespace Prism.Metadata.Builders;

public readonly union TypeDescriptorBuilder(
    TypeDefinitionBuilder,
    TypeReference,
    TypeSpecBuilder,
    TypeAliasBuilder,
    TypeParameterDefinitionBuilder
);

public sealed class TypeDefinitionBuilder(
    TypeDefHandle handle,
    string name,
    MemberContainerDefinitionBuilder parent,
    AssemblyDefinitionBuilder assembly
)
    : MemberContainerDefinitionBuilder(name, assembly),
        IAttributeHolderDefinitionBuilder,
        IGenericContainerDefinitionBuilder
{
    private readonly List<EnumOrdinalDefinitionBuilder> _enumOrdinals = [];
    private readonly List<ParameterDefinitionBuilder> _attributeParameters = [];
    private readonly List<CustomAttributeDefinitionBuilder> _customAttributes = [];
    private readonly List<GenericParameterDefinitionBuilder> _genericParameters = [];

    public new TypeDefHandle Handle { get; } = handle;

    public MemberContainerDefinitionBuilder Parent { get; } = parent;

    internal NamedTypeAttributes Attributes { get; private set; }

    public NamedTypeKind Kind
    {
        get => Attributes.Kind;
        set => Attributes = Attributes with { Kind = value };
    }

    public Accessibility Accessibility
    {
        get => Attributes.Accessibility;
        set => Attributes = Attributes with { Accessibility = value };
    }

    public bool IsFileLocal
    {
        get => Attributes.IsFileLocal;
        set => Attributes = Attributes with { IsFileLocal = value };
    }

    public SpecialType SpecialType
    {
        get => Attributes.SpecialType;
        set => Attributes = Attributes with { SpecialType = value };
    }

    public TypeDescriptorBuilder? BaseType { get; set; }

    public ReadOnlyCollection<EnumOrdinalDefinitionBuilder> EnumOrdinals => _enumOrdinals.AsReadOnly();

    public ReadOnlyCollection<ParameterDefinitionBuilder> AttributeParameters => _attributeParameters.AsReadOnly();

    public ReadOnlyCollection<CustomAttributeDefinitionBuilder> CustomAttributes => _customAttributes.AsReadOnly();

    public ReadOnlyCollection<GenericParameterDefinitionBuilder> GenericParameters => _genericParameters.AsReadOnly();

    public List<TypeDescriptorBuilder> Concepts { get; } = [];

    public Dictionary<FunctionDescriptorBuilder, FunctionDefinitionBuilder> MethodImplementations { get; } =
        new(UnionEqualityComparer<FunctionDescriptorBuilder>.Default);

    public Dictionary<PropertyDescriptorBuilder, PropertyDefinitionBuilder> PropertyImplementations { get; } =
        new(UnionEqualityComparer<PropertyDescriptorBuilder>.Default);

    protected override MemberContainerDefHandle GetHandle()
    {
        return Handle;
    }

    public EnumOrdinalDefinitionBuilder AddEnumOrdinal(string name, ulong bits)
    {
        var ordinal = Assembly.AddEnumOrdinal(name, _enumOrdinals.Count, bits, this);
        _enumOrdinals.Add(ordinal);
        return ordinal;
    }

    public ParameterDefinitionBuilder AddAttributeParameter(string name, TypeDescriptorBuilder type)
    {
        var parameter = Assembly.AddParameter(name, type, _attributeParameters.Count, this);
        _attributeParameters.Add(parameter);
        return parameter;
    }

    public CustomAttributeDefinitionBuilder AddCustomAttribute(TypeDescriptorBuilder type)
    {
        var attribute = Assembly.AddCustomAttribute(type, this);
        _customAttributes.Add(attribute);
        return attribute;
    }

    public TypeParameterDefinitionBuilder AddTypeParameter(string name)
    {
        var param = Assembly.AddTypeParameter(name, _genericParameters.Count, this);
        _genericParameters.Add(param);
        return param;
    }

    public ConstantParameterDefinitionBuilder AddConstantParameter(string name)
    {
        var param = Assembly.AddConstantParameter(name, _genericParameters.Count, this);
        _genericParameters.Add(param);
        return param;
    }

    internal TypeDefinition ToDefinition(IReferenceHandler handler)
    {
        return TypeDefinition.Mapper.ToDefinition(this, handler);
    }
}
