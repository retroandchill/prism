using System.Collections.Immutable;
using System.Diagnostics;
using Prism.Metadata.BoundTree.Builders;
using Prism.Metadata.Builders;
using Prism.Metadata.Serialization;
using Prism.Utils;
using Riok.Mapperly.Abstractions;
using Riok.Mapperly.Abstractions.ReferenceHandling;

namespace Prism.Metadata.Symbols;

internal readonly union AssociatedSymbol(FunctionDefinition, VariableDefinition);

public readonly union PropertyDescriptor(PropertyDefinition, PropertyReference)
{
    public PropertyDescriptorHandle Handle =>
        this switch
        {
            PropertyDefinition descriptor => descriptor.Handle,
            PropertyReference reference => reference.Handle,
        };
}

public sealed partial class PropertyDefinition : IAttributeHolderDefinition
{
    private enum AssociatedSymbolState : byte
    {
        Uninitialized,
        Computing,
        Computed,
    }

    private AssociatedSymbolState _associatedSymbolState;
    private readonly TypeHandle _type;
    private readonly MetadataReader? _reader;

    internal PropertyDefinition(
        PropertyHandle handle,
        PropertyAttributes attributes,
        string name,
        TypeHandle type,
        MemberContainerDefHandle parent,
        MetadataReader reader
    )
    {
        Handle = handle;
        Attributes = attributes;
        Name = name;
        ParentHandle = parent;
        _type = type;
        _reader = reader;
    }

    [MapperConstructor]
    private PropertyDefinition(
        PropertyHandle handle,
        PropertyAttributes attributes,
        string name,
        TypeDescriptor type,
        MemberContainerDefinition parent
    )
    {
        Handle = handle;
        Attributes = attributes;
        Name = name;
        Parent = parent;
        Type = type;
    }

    public PropertyHandle Handle { get; }

    internal PropertyAttributes Attributes { get; }

    public Accessibility Accessibility => Attributes.Accessibility;

    public bool IsFileLocal => Attributes.IsFileLocal;

    public bool IsStatic => Attributes.IsStatic;

    public bool IsIndexer => Attributes.IsIndexer;

    public string Name { get; }

    public MemberContainerDefHandle ParentHandle { get; private set; }

    public MemberContainerDefinition Parent
    {
        get
        {
            if (field is not null)
                return field;

            Debug.Assert(_reader is not null);
            Interlocked.CompareExchange(ref field, _reader.GetMemberContainerDef(ParentHandle), null);
            return field;
        }
        private set
        {
            field = value;
            ParentHandle = value.Handle;
        }
    }

    public TypeDescriptor Type
    {
        get
        {
            if (field.Value is not null)
                return field;

            Debug.Assert(_reader is not null);
            UnionInterlocked.Initialize(ref field, _reader.GetTypeDescriptor(_type));
            return field;
        }
    }

    public ImmutableArray<FunctionDefinition> GetMethods
    {
        get
        {
            EnsureAssociatedSymbolsComputed();
            return field;
        }
        private set;
    }

    public FunctionDefinition? SetMethod
    {
        get
        {
            EnsureAssociatedSymbolsComputed();
            return field;
        }
        private set;
    }

    public VariableDefinition? BackingField
    {
        get
        {
            EnsureAssociatedSymbolsComputed();
            return field;
        }
        private set;
    }

    private void EnsureAssociatedSymbolsComputed()
    {
        if (Volatile.Read(ref _associatedSymbolState) == AssociatedSymbolState.Computed)
            return;

        Debug.Assert(_reader is not null);
        var associations = _reader.PropertyAssociations.GetValueOrDefault(Handle, []);
        var getMethods = ImmutableArray.CreateBuilder<FunctionDefinition>();
        FunctionDefinition? setMethod = null;
        VariableDefinition? backingField = null;
        foreach (var symbol in associations.Select(handle => _reader.GetAssociatedSymbol(handle)))
        {
            switch (symbol)
            {
                case FunctionDefinition functionDefinition:
                    if (functionDefinition.Kind == FunctionKind.PropertySet)
                    {
                        setMethod = functionDefinition;
                    }
                    else
                    {
                        getMethods.Add(functionDefinition);
                    }
                    break;
                case VariableDefinition variableDefinition:
                    backingField = variableDefinition;
                    break;
            }
        }
        if (
            Interlocked.CompareExchange(
                ref _associatedSymbolState,
                AssociatedSymbolState.Computing,
                AssociatedSymbolState.Uninitialized
            ) == AssociatedSymbolState.Uninitialized
        )
        {
            GetMethods = getMethods.DrainToImmutable();
            SetMethod = setMethod;
            BackingField = backingField;
        }

        var spinWait = new SpinWait();
        while (Volatile.Read(ref _associatedSymbolState) != AssociatedSymbolState.Computed)
            spinWait.SpinOnce();
    }

    public ImmutableArray<ParameterDefinition> Parameters
    {
        get
        {
            if (!field.IsDefault)
                return field;

            Debug.Assert(_reader is not null);
            var mappings = _reader.ParametersByParent.GetValueOrDefault(Handle, []);
            ImmutableInterlocked.InterlockedInitialize(ref field, [.. mappings.Select(_reader.GetParameter)]);
            return field;
        }
        private set;
    }

    public ImmutableArray<CustomAttributeDefinition> CustomAttributes
    {
        get
        {
            if (!field.IsDefault)
                return field;

            Debug.Assert(_reader is not null);
            var mappings = _reader.CustomAttributesByMember.GetValueOrDefault(Handle, []);
            ImmutableInterlocked.InterlockedInitialize(ref field, [.. mappings.Select(_reader.GetCustomAttribute)]);
            return field;
        }
        private set;
    }

    [Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target, UseReferenceHandling = true)]
    [UseStaticMapper(typeof(MemberContainerDefinition.Mapper))]
    [UseStaticMapper(typeof(TypeDefinition.Mapper))]
    [UseStaticMapper(typeof(DescriptorMapper))]
    [UseStaticMapper(typeof(MetadataBuilderMapper))]
    [UseStaticMapper(typeof(CustomAttributeDefinition.Mapper))]
    [UseStaticMapper(typeof(ParameterDefinition.Mapper))]
    [UseStaticMapper(typeof(FunctionDefinition.Mapper))]
    [UseStaticMapper(typeof(VariableDefinition.Mapper))]
    internal static partial class Mapper
    {
        [MapperIgnoreTarget(nameof(ParentHandle))]
        [MapValue(nameof(_associatedSymbolState), AssociatedSymbolState.Computed)]
        public static partial PropertyDefinition ToDefinition(
            PropertyDefinitionBuilder builder,
            [ReferenceHandler] IReferenceHandler handler
        );
    }
}
