// @file FunctionDefinitionBuilder.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.ObjectModel;
using Prism.Metadata.BoundTree.Builders;
using Prism.Metadata.Symbols;
using Riok.Mapperly.Abstractions.ReferenceHandling;

namespace Prism.Metadata.Builders;

public readonly union FunctionDescriptorBuilder(FunctionDefinitionBuilder, FunctionReferenceBuilder)
{
    public FunctionDescriptorHandle Handle
    {
        get
        {
            return this switch
            {
                FunctionDefinitionBuilder def => def.Handle,
                FunctionReferenceBuilder @ref => @ref.Handle,
            };
        }
    }
}

public sealed class FunctionDefinitionBuilder : IAttributeHolderDefinitionBuilder, IGenericContainerDefinitionBuilder
{
    private readonly AssemblyDefinitionBuilder _assembly;
    private readonly List<ParameterDefinitionBuilder> _parameters = [];
    private readonly List<CustomAttributeDefinitionBuilder> _customAttributes = [];
    private readonly List<GenericParameterDefinitionBuilder> _genericParameters = [];

    internal FunctionDefinitionBuilder(
        FunctionHandle handle,
        string name,
        MemberContainerDefinitionBuilder parent,
        AssemblyDefinitionBuilder assembly
    )
    {
        Handle = handle;
        Name = name;
        Parent = parent;
        _assembly = assembly;
    }

    public FunctionHandle Handle { get; }

    internal FunctionAttributes Attributes { get; private set; }

    public Accessibility Accessibility
    {
        get => Attributes.Accessibility;
        set => Attributes = Attributes with { Accessibility = value };
    }

    public bool IsExtern
    {
        get => Attributes.IsExtern;
        set => Attributes = Attributes with { IsExtern = value };
    }

    public bool IsFileLocal
    {
        get => Attributes.IsFileLocal;
        set => Attributes = Attributes with { IsFileLocal = value };
    }

    public FunctionKind Kind
    {
        get => Attributes.Kind;
        set => Attributes = Attributes with { Kind = value };
    }

    public bool IsDefaultDefined
    {
        get => Attributes.IsDefaultDefined;
        set => Attributes = Attributes with { IsDefaultDefined = value };
    }

    public string Name { get; }

    public MemberContainerDefinitionBuilder Parent { get; }

    public TypeDescriptorBuilder ReturnType { get; set; }

    public TypeDescriptorBuilder? ReceiverType { get; set; }

    public TypeDescriptorBuilder? LoweredReceiverType { get; set; }

    public ReceiverQualifier ReceiverQualifier
    {
        get => Attributes.ReceiverQualifier;
        set => Attributes = Attributes with { ReceiverQualifier = value };
    }

    public ReadOnlyCollection<ParameterDefinitionBuilder> Parameters => _parameters.AsReadOnly();

    public ReadOnlyCollection<GenericParameterDefinitionBuilder> GenericParameters => _genericParameters.AsReadOnly();

    public ReadOnlyCollection<CustomAttributeDefinitionBuilder> CustomAttributes => _customAttributes.AsReadOnly();

    public MetadataStatementBuilder? Body
    {
        get;
        set
        {
            field = value;
            _assembly.SetFunctionBody(Handle, value);
        }
    }

    public PropertyDefinitionBuilder? AssociatedSymbol { get; internal set; }

    public ParameterDefinitionBuilder AddParameter(string name, TypeDescriptorBuilder type)
    {
        var parameter = _assembly.AddParameter(name, type, _parameters.Count, this);
        _parameters.Add(parameter);
        return parameter;
    }

    public TypeParameterDefinitionBuilder AddTypeParameter(string name)
    {
        var param = _assembly.AddTypeParameter(name, _genericParameters.Count, this);
        _genericParameters.Add(param);
        return param;
    }

    public ConstantParameterDefinitionBuilder AddConstantParameter(string name)
    {
        var param = _assembly.AddConstantParameter(name, _genericParameters.Count, this);
        _genericParameters.Add(param);
        return param;
    }

    public CustomAttributeDefinitionBuilder AddCustomAttribute(TypeDescriptorBuilder type)
    {
        var attribute = _assembly.AddCustomAttribute(type, this);
        _customAttributes.Add(attribute);
        return attribute;
    }

    public LabelDefinitionBuilder AddLabel(string name)
    {
        return _assembly.AddLabel(name, this);
    }

    public LocalVariableDefinitionBuilder AddLocalVariable(string name, TypeDescriptorBuilder type)
    {
        return _assembly.AddLocalVariable(name, type, this);
    }

    internal FunctionDefinition ToDefinition(IReferenceHandler handler)
    {
        return FunctionDefinition.Mapper.ToDefinition(this, handler);
    }
}
