using System.Collections.ObjectModel;
using Prism.Metadata.Symbols;
using Riok.Mapperly.Abstractions.ReferenceHandling;

namespace Prism.Metadata.Builders;

public readonly union PropertyDescriptorBuilder(PropertyDefinitionBuilder, PropertyReference);

public sealed class PropertyDefinitionBuilder : IAttributeHolderDefinitionBuilder
{
    private readonly AssemblyDefinitionBuilder _assembly;
    private readonly List<ParameterDefinitionBuilder> _parameters = [];
    private readonly List<FunctionDefinitionBuilder> _getMethods = [];
    private readonly List<CustomAttributeDefinitionBuilder> _customAttributes = [];

    internal PropertyDefinitionBuilder(
        PropertyHandle handle,
        string name,
        TypeDescriptorBuilder type,
        MemberContainerDefinitionBuilder parent,
        AssemblyDefinitionBuilder assembly
    )
    {
        Handle = handle;
        Name = name;
        Type = type;
        Parent = parent;
        _assembly = assembly;
    }

    public PropertyHandle Handle { get; }

    internal PropertyAttributes Attributes { get; private set; }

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

    public bool IsStatic
    {
        get => Attributes.IsStatic;
        set => Attributes = Attributes with { IsStatic = value };
    }

    public bool IsIndexer
    {
        get => Attributes.IsIndexer;
        set => Attributes = Attributes with { IsIndexer = value };
    }

    public string Name { get; }

    public TypeDescriptorBuilder Type { get; }

    public MemberContainerDefinitionBuilder Parent { get; }

    public ReadOnlyCollection<FunctionDefinitionBuilder> GetMethods => _getMethods.AsReadOnly();

    public void AddGetMethod(FunctionDefinitionBuilder function)
    {
        _getMethods.Add(function);
        function.AssociatedSymbol = this;
    }

    public FunctionDefinitionBuilder? SetMethod
    {
        get;
        set
        {
            field?.AssociatedSymbol = null;
            field = value;
            value?.AssociatedSymbol = this;
        }
    }

    public VariableDefinitionBuilder? BackingField
    {
        get;
        set
        {
            field?.AssociatedSymbol = null;
            field = value;
            value?.AssociatedSymbol = this;
        }
    }

    public ReadOnlyCollection<ParameterDefinitionBuilder> Parameters => _parameters.AsReadOnly();

    public ParameterDefinitionBuilder AddParameter(string name, TypeDescriptorBuilder type)
    {
        var parameter = _assembly.AddParameter(name, type, _parameters.Count, this);
        _parameters.Add(parameter);
        return parameter;
    }

    public ReadOnlyCollection<CustomAttributeDefinitionBuilder> CustomAttributes => _customAttributes.AsReadOnly();

    public CustomAttributeDefinitionBuilder AddCustomAttribute(TypeDescriptorBuilder type)
    {
        var attribute = _assembly.AddCustomAttribute(type, this);
        _customAttributes.Add(attribute);
        return attribute;
    }

    internal PropertyDefinition ToDefinition(IReferenceHandler handler)
    {
        return PropertyDefinition.Mapper.ToDefinition(this, handler);
    }
}
