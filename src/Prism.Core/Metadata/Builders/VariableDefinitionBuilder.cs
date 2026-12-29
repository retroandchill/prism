// @file VariableDefinitionBuilder.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using Prism.Metadata.BoundTree.Builders;
using Prism.Metadata.Symbols;
using Riok.Mapperly.Abstractions.ReferenceHandling;
using ConstantValue = Prism.Semantic.Constants.ConstantValue;

namespace Prism.Metadata.Builders;

public readonly union FieldOrPropertyDescriptorBuilder(
    VariableDefinitionBuilder,
    VariableReference,
    PropertyDefinitionBuilder,
    PropertyReference
)
{
    public static implicit operator FieldOrPropertyDescriptorBuilder(PropertyDescriptorBuilder variable)
    {
        return Unsafe.As<PropertyDescriptorBuilder, FieldOrPropertyDescriptorBuilder>(ref variable);
    }
}

public readonly union VariableDescriptorBuilder(
    VariableDefinitionBuilder,
    VariableReference,
    LocalVariableDefinitionBuilder
);

public sealed class VariableDefinitionBuilder : IAttributeHolderDefinitionBuilder
{
    private readonly AssemblyDefinitionBuilder _assembly;
    private readonly List<CustomAttributeDefinitionBuilder> _customAttributes = [];

    internal VariableDefinitionBuilder(
        VariableHandle handle,
        string name,
        int ordinal,
        TypeDescriptorBuilder type,
        MemberContainerDefinitionBuilder parent,
        AssemblyDefinitionBuilder assembly
    )
    {
        Handle = handle;
        Name = name;
        Ordinal = ordinal;
        Type = type;
        Parent = parent;
        _assembly = assembly;
    }

    public VariableHandle Handle { get; }

    public int Ordinal { get; }

    internal VariableAttributes Attributes { get; private set; }

    public VariableKind Kind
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

    public string Name { get; }

    public MemberContainerDefinitionBuilder Parent { get; }

    public TypeDescriptorBuilder Type { get; }

    public ConstantValue? ConstantValue { get; set; }

    public MetadataExpressionBuilder? Initializer
    {
        get;
        set
        {
            field = value;
            _assembly.SetVariableInitializer(Handle, value);
        }
    }

    public PropertyDefinitionBuilder? AssociatedSymbol { get; internal set; }

    public ReadOnlyCollection<CustomAttributeDefinitionBuilder> CustomAttributes => _customAttributes.AsReadOnly();

    public CustomAttributeDefinitionBuilder AddCustomAttribute(TypeDescriptorBuilder type)
    {
        var attribute = _assembly.AddCustomAttribute(type, this);
        _customAttributes.Add(attribute);
        return attribute;
    }

    internal VariableDefinition ToDefinition(IReferenceHandler handler)
    {
        return VariableDefinition.Mapper.ToDefinition(this, handler);
    }
}
