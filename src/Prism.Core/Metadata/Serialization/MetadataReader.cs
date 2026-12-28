using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Collections.Immutable;
using Prism.Metadata.BoundTree;
using Prism.Metadata.Symbols;
using Prism.Utils;
using ZLinq;
using ConstantValue = Prism.Semantic.Constants.ConstantValue;

namespace Prism.Metadata.Serialization;

using AssemblyRefReader = TableRowReader<AssemblyReferenceRow, AssemblyReference>;
using ConstantParameterReader = TableRowReader<ConstantParameterRow, ConstantParameterDefinition>;
using ConstParameterContainerMap = FrozenDictionary<GenericContainerDefHandle, ImmutableArray<ConstantParameterHandle>>;
using CustomAttributeMap = FrozenDictionary<AttributeHolderHandle, ImmutableArray<CustomAttributeHandle>>;
using CustomAttributeReader = TableRowReader<CustomAttributeRow, CustomAttributeDefinition>;
using EnumOrdinalMap = FrozenDictionary<TypeDefHandle, ImmutableArray<EnumOrdinalHandle>>;
using EnumOrdinalReader = TableRowReader<EnumOrdinalRow, EnumOrdinalDefinition>;
using FunctionContainerMap = FrozenDictionary<MemberContainerDefHandle, ImmutableArray<FunctionHandle>>;
using FunctionReader = TableRowReader<FunctionRow, FunctionDefinition>;
using FunctionRefReader = TableRowReader<FunctionReferenceRow, FunctionReference>;
using LabelReader = TableRowReader<LabelRow, LabelDefinition>;
using LocalVariableReader = TableRowReader<LocalVariableRow, LocalVariableDefinition>;
using MethodImplementations = FrozenDictionary<
    TypeDefHandle,
    FrozenDictionary<FunctionDescriptorHandle, FunctionHandle>
>;
using NamespaceDefReader = TableRowReader<NamespaceDefRow, NamespaceDefinition>;
using NamespaceParentMap = FrozenDictionary<NamespaceDefHandle, ImmutableArray<NamespaceDefHandle>>;
using NamespaceRefReader = TableRowReader<NamespaceRefRow, NamespaceReference>;
using ParameterContainerMap = FrozenDictionary<ParameterOwnerHandle, ImmutableArray<ParameterHandle>>;
using ParameterReader = TableRowReader<ParameterRow, ParameterDefinition>;
using PropertyContainerMap = FrozenDictionary<MemberContainerDefHandle, ImmutableArray<PropertyHandle>>;
using PropertyImplementations = FrozenDictionary<
    TypeDefHandle,
    FrozenDictionary<PropertyDescriptorHandle, PropertyHandle>
>;
using PropertyReader = TableRowReader<PropertyRow, PropertyDefinition>;
using PropertyRefReader = TableRowReader<PropertyReferenceRow, PropertyReference>;
using TypeAliasContainerMap = FrozenDictionary<MemberContainerDefHandle, ImmutableArray<TypeAliasHandle>>;
using TypeAliasReader = TableRowReader<TypeAliasRow, TypeAlias>;
using TypeContainerMap = FrozenDictionary<MemberContainerDefHandle, ImmutableArray<TypeDefHandle>>;
using TypeDefReader = TableRowReader<TypeDefinitionRow, TypeDefinition>;
using TypeParameterContainerMap = FrozenDictionary<GenericContainerDefHandle, ImmutableArray<TypeParameterHandle>>;
using TypeParameterReader = TableRowReader<TypeParameterRow, TypeParameterDefinition>;
using TypeRefReader = TableRowReader<TypeReferenceRow, TypeReference>;
using VariableContainerMap = FrozenDictionary<MemberContainerDefHandle, ImmutableArray<VariableHandle>>;
using VariableReader = TableRowReader<VariableRow, VariableDefinition>;
using VariableRefReader = TableRowReader<VariableReferenceRow, VariableReference>;

internal sealed class MetadataReader
{
    private NamespaceDefinition? _globalNamespace;
    private readonly StringHeapReader _stringHeap;
    private readonly BlobHeapReader _blobHeap;
    private readonly AssemblyRefReader _assemblyRefs;
    private readonly NamespaceDefReader _namespaceDefs;
    private readonly NamespaceRefReader _namespaceRefs;
    private readonly TypeDefReader _typeDefs;
    private readonly TypeRefReader _typeRefs;
    private readonly TypeSpecHeapReader _typeSpecs;
    private readonly TypeParameterReader _typeParameters;
    private readonly ConstantParameterReader _constantParameters;
    private readonly TypeAliasReader _typeAliases;
    private readonly VariableReader _variables;
    private readonly FunctionReader _functions;
    private readonly ParameterReader _parameters;
    private readonly PropertyReader _properties;
    private readonly EnumOrdinalReader _enumOrdinals;
    private readonly CustomAttributeReader _customAttributes;
    private readonly LabelReader _labels;
    private readonly LocalVariableReader _localVariables;
    private readonly VariableRefReader _variableRefs;
    private readonly FunctionRefReader _functionRefs;
    private readonly PropertyRefReader _propertyRefs;
    private readonly LooseExpressionHeapReader _looseExpressions;
    private readonly StatementBodyHeapReader _statementBodies;

    private readonly ConcurrentDictionary<ConstantHandle, ConstantValue> _constantsCache = new();

    public MetadataReader(in MetadataLayout layout)
    {
        _stringHeap = new StringHeapReader(layout.StringHeap.Memory, layout.StringHeap.Count);
        _blobHeap = new BlobHeapReader(layout.BlobHeap.Memory, layout.BlobHeap.Count);

        _assemblyRefs = new AssemblyRefReader(layout.AssemblyReferences, CreateAssemblyRef);
        _namespaceDefs = new NamespaceDefReader(layout.NamespaceDefinitions, CreateNamespaceDef);
        _namespaceByParent = _namespaceDefs.RegisterAdditionalWork(
            CreateMemberMap<NamespaceDefRow, NamespaceDefHandle>
        );

        _namespaceRefs = new NamespaceRefReader(layout.NamespaceReferences, CreateNamespaceRef);
        _typeDefs = new TypeDefReader(layout.TypeDefinitions, CreateTypeDef);
        _typeRefs = new TypeRefReader(layout.TypeReferences, CreateTypeRef);
        _typeDefsByParent = _typeDefs.RegisterAdditionalWork(
            CreateMemberMap<TypeDefinitionRow, MemberContainerDefHandle, TypeDefHandle>
        );

        _typeSpecs = new TypeSpecHeapReader(layout.TypeSpecHeap.Memory, layout.TypeSpecHeap.Count, this);

        _typeAliases = new TypeAliasReader(layout.TypeAliases, CreateTypeAlias);
        _typeAliasesByParent = _typeAliases.RegisterAdditionalWork(
            CreateMemberMap<TypeAliasRow, MemberContainerDefHandle, TypeAliasHandle>
        );

        _typeParameters = new TypeParameterReader(layout.TypeParameters, CreateTypeParameter);
        _typeParametersByParent = _typeParameters.RegisterAdditionalWork(
            CreateOrderedMemberMap<TypeParameterRow, GenericContainerDefHandle, TypeParameterHandle>
        );

        _constantParameters = new ConstantParameterReader(layout.ConstantParameters, CreateConstantParameter);
        _constantParametersByParent = _constantParameters.RegisterAdditionalWork(
            CreateOrderedMemberMap<ConstantParameterRow, GenericContainerDefHandle, ConstantParameterHandle>
        );

        _variables = new VariableReader(layout.Variables, CreateVariable);
        _variablesByParent = _variables.RegisterAdditionalWork(
            CreateOrderedMemberMap<VariableRow, MemberContainerDefHandle, VariableHandle>
        );
        _functions = new FunctionReader(layout.Functions, CreateFunction);
        _functionsByParent = _functions.RegisterAdditionalWork(
            CreateMemberMap<FunctionRow, MemberContainerDefHandle, FunctionHandle>
        );
        _parameters = new ParameterReader(layout.Parameters, CreateParameter);
        _parametersByParent = _parameters.RegisterAdditionalWork(
            CreateOrderedMemberMap<ParameterRow, ParameterOwnerHandle, ParameterHandle>
        );

        _properties = new PropertyReader(layout.Properties, CreateProperty);
        _propertiesByParent = _properties.RegisterAdditionalWork(
            CreateMemberMap<PropertyRow, MemberContainerDefHandle, PropertyHandle>
        );

        _enumOrdinals = new EnumOrdinalReader(layout.EnumOrdinals, CreateEnumOrdinal);
        _ordinalsByParent = _enumOrdinals.RegisterAdditionalWork(
            CreateOrderedMemberMap<EnumOrdinalRow, TypeDefHandle, EnumOrdinalHandle>
        );

        _customAttributes = new CustomAttributeReader(layout.CustomAttributes, CreateCustomAttribute);
        _customAttributesByMember = _customAttributes.RegisterAdditionalWork(
            CreateMemberMap<CustomAttributeRow, AttributeHolderHandle, CustomAttributeHandle>
        );

        _labels = new LabelReader(layout.Labels, CreateLabel);
        _localVariables = new LocalVariableReader(layout.LocalVariables, CreateLocalVariable);

        PropertyAssociations = layout
            .PropertyAssociations.GroupBy(x => x.Property)
            .ToFrozenDictionary(x => x.Key, x => x.Select(y => y.AssociatedSymbol).ToImmutableArray());
        ReversePropertyAssociations = layout.PropertyAssociations.ToFrozenDictionary(
            x => x.AssociatedSymbol,
            x => x.Property
        );

        ConceptSatisfactions = layout
            .ConceptSatisfactions.GroupBy(x => x.Type)
            .ToFrozenDictionary(x => x.Key, x => x.Select(y => y.Concept).ToImmutableArray());

        MethodImplementations = layout
            .MethodImplementations.GroupBy(x => x.Owner)
            .ToFrozenDictionary(x => x.Key, x => x.ToFrozenDictionary(y => y.Original, y => y.Implementation));
        PropertyImplementations = layout
            .PropertyImplementations.GroupBy(x => x.Owner)
            .ToFrozenDictionary(x => x.Key, x => x.ToFrozenDictionary(y => y.Original, y => y.Implementation));
        TypeParameterConstraints = layout
            .TypeParameterConstraints.GroupBy(x => x.TypeParameter)
            .ToFrozenDictionary(x => x.Key, x => x.Select(y => y.ConstraintType).ToImmutableArray());

        _variableRefs = new VariableRefReader(layout.VariableReferences, CreateVariableRef);
        _functionRefs = new FunctionRefReader(layout.FunctionReferences, CreateFunctionRef);
        _propertyRefs = new PropertyRefReader(layout.PropertyReferences, CreatePropertyRef);

        VariableInitializerMapping = layout
            .VariableInitializerLookup.AsValueEnumerable()
            .ToFrozenDictionary(x => x.Variable, x => x.Initializer);
        _looseExpressions = new LooseExpressionHeapReader(
            layout.LooseExpressionHeap.Memory,
            layout.LooseExpressionHeap.Count,
            this
        );

        FunctionBodyMapping = layout
            .FunctionBodyLookup.AsValueEnumerable()
            .ToFrozenDictionary(x => x.Function, x => x.Body);
        _statementBodies = new StatementBodyHeapReader(
            layout.StatementBodyHeap.Memory,
            layout.StatementBodyHeap.Count,
            this
        );
    }

    public string GetString(StringHandle handle)
    {
        return _stringHeap.GetValue(handle.Id);
    }

    internal T GetBlob<T>(BlobHandle handle)
    {
        return _blobHeap.GetValue<T>(handle.Id);
    }

    public int ReferencedAssembliesCount => _assemblyRefs.Count;

    public AssemblyReference GetAssemblyRef(AssemblyRefHandle handle)
    {
        return _assemblyRefs.GetRow(handle.Id);
    }

    private AssemblyReference CreateAssemblyRef(int rowId, in AssemblyReferenceRow row)
    {
        return new AssemblyReference(AssemblyRefHandle.FromRowId(rowId), MapAssemblyIdentity(row.Identity));
    }

    public AssemblyIdentity MapAssemblyIdentity(AssemblyIdentityData data)
    {
        var assemblyName = GetString(data.Name);
        var version = data.Version.ToVersion();
        return new AssemblyIdentity(assemblyName, version);
    }

    public NamespaceOrAssemblyReference GetNamespaceOrAssemblyReference(NamespaceOrAssemblyRefHandle handle)
    {
        return handle switch
        {
            AssemblyRefHandle asm => GetAssemblyRef(asm),
            NamespaceRefHandle ns => GetNamespaceRef(ns),
        };
    }

    public MemberContainerDefinition GetMemberContainerDef(MemberContainerDefHandle handle)
    {
        return handle switch
        {
            NamespaceDefHandle ns => GetNamespaceDef(ns),
            TypeDefHandle type => GetTypeDef(type),
        };
    }

    public MemberContainerReference GetMemberContainerRef(MemberContainerRefHandle handle)
    {
        return handle switch
        {
            AssemblyRefHandle asm => GetAssemblyRef(asm),
            NamespaceRefHandle ns => GetNamespaceRef(ns),
            TypeRefHandle type => GetTypeRef(type),
        };
    }

    public int NamespaceDefinitionsCount => _namespaceDefs.Count;

    public NamespaceDefinition GetNamespaceDef(NamespaceDefHandle handle)
    {
        if (!handle.IsNone)
            return _namespaceDefs.GetRow(handle.Id);

        if (_globalNamespace is not null)
            return _globalNamespace;

        Interlocked.CompareExchange(
            ref _globalNamespace,
            new NamespaceDefinition(NamespaceDefHandle.None, CommonNames.Global, NamespaceDefHandle.None, this),
            null
        );

        return _globalNamespace;
    }

    private readonly RegisteredLazy<NamespaceParentMap> _namespaceByParent;
    public NamespaceParentMap NamespaceDefsByParent => _namespaceByParent.Value;

    private NamespaceDefinition CreateNamespaceDef(int rowId, in NamespaceDefRow row)
    {
        var name = GetString(row.Name);
        return new NamespaceDefinition(NamespaceDefHandle.FromRowId(rowId), name, row.Parent, this);
    }

    public int NamespaceReferenceCount => _namespaceRefs.Count;

    public NamespaceReference GetNamespaceRef(NamespaceRefHandle handle)
    {
        return _namespaceRefs.GetRow(handle.Id);
    }

    private NamespaceReference CreateNamespaceRef(int rowId, in NamespaceRefRow row)
    {
        return new NamespaceReference(NamespaceRefHandle.FromRowId(rowId), GetString(row.Name), row.Parent, this);
    }

    public int TypeDefinitionsCount => _typeDefs.Count;

    public TypeDefinition GetTypeDef(TypeDefHandle handle)
    {
        return _typeDefs.GetRow(handle.Id);
    }

    private TypeDefinition CreateTypeDef(int rowId, in TypeDefinitionRow row)
    {
        return new TypeDefinition(
            TypeDefHandle.FromRowId(rowId),
            row.Attributes,
            GetString(row.Name),
            row.Container,
            row.Base,
            this
        );
    }

    private readonly RegisteredLazy<TypeContainerMap> _typeDefsByParent;

    public TypeContainerMap TypeDefsByParent => _typeDefsByParent.Value;

    public FrozenDictionary<TypeDefHandle, ImmutableArray<TypeHandle>> ConceptSatisfactions { get; }

    public int TypeReferenceCount => _typeRefs.Count;

    public TypeReference GetTypeRef(TypeRefHandle handle)
    {
        return _typeRefs.GetRow(handle.Id);
    }

    private TypeReference CreateTypeRef(int rowId, in TypeReferenceRow row)
    {
        return new TypeReference(TypeRefHandle.FromRowId(rowId), GetString(row.Name), row.Container, this);
    }

    public int TypeSpecificationCount => _typeSpecs.Count;

    public TypeSpecification GetTypeSpec(TypeSpecHandle handle)
    {
        return _typeSpecs.GetValue(handle.Id);
    }

    public TypeAlias GetTypeAlias(TypeAliasHandle handle)
    {
        return _typeAliases.GetRow(handle.Id);
    }

    private TypeAlias CreateTypeAlias(int rowId, in TypeAliasRow row)
    {
        return new TypeAlias(
            TypeAliasHandle.FromRowId(rowId),
            row.Attributes,
            GetString(row.Name),
            row.AliasedType,
            row.Container,
            this
        );
    }

    private readonly RegisteredLazy<TypeAliasContainerMap> _typeAliasesByParent;
    public TypeAliasContainerMap TypeAliasesByParent => _typeAliasesByParent.Value;

    public int TypeParameterCount => _typeParameters.Count;

    public TypeParameterDefinition GetTypeParameter(TypeParameterHandle handle)
    {
        return _typeParameters.GetRow(handle.Id);
    }

    private TypeParameterDefinition CreateTypeParameter(int rowId, in TypeParameterRow row)
    {
        return new TypeParameterDefinition(
            TypeParameterHandle.FromRowId(rowId),
            row.Attributes,
            GetString(row.Name),
            row.Ordinal,
            row.Container,
            this
        );
    }

    private readonly RegisteredLazy<TypeParameterContainerMap> _typeParametersByParent;

    public TypeParameterContainerMap TypeParametersByParent => _typeParametersByParent.Value;

    public FrozenDictionary<TypeParameterHandle, ImmutableArray<TypeHandle>> TypeParameterConstraints { get; }

    public int ConstantParameterCount => _constantParameters.Count;

    public ConstantParameterDefinition GetConstantParameter(ConstantParameterHandle handle)
    {
        return _constantParameters.GetRow(handle.Id);
    }

    private ConstantParameterDefinition CreateConstantParameter(int rowId, in ConstantParameterRow row)
    {
        return new ConstantParameterDefinition(
            ConstantParameterHandle.FromRowId(rowId),
            GetString(row.Name),
            row.Type,
            row.Ordinal,
            row.Container,
            this
        );
    }

    private readonly RegisteredLazy<ConstParameterContainerMap> _constantParametersByParent;

    public ConstParameterContainerMap ConstantParametersByParent => _constantParametersByParent.Value;

    public TypeDescriptor GetTypeDescriptor(TypeHandle handle)
    {
        return handle switch
        {
            TypeDefHandle def => GetTypeDef(def),
            TypeRefHandle @ref => GetTypeRef(@ref),
            TypeSpecHandle spec => GetTypeSpec(spec),
            TypeAliasHandle alias => GetTypeAlias(alias),
            TypeParameterHandle param => GetTypeParameter(param),
        };
    }

    private readonly RegisteredLazy<VariableContainerMap> _variablesByParent;
    public VariableContainerMap VariablesByParent => _variablesByParent.Value;

    public int VariableCount => _variables.Count;

    public VariableDefinition GetVariable(VariableHandle handle)
    {
        return _variables.GetRow(handle.Id);
    }

    private VariableDefinition CreateVariable(int rowId, in VariableRow row)
    {
        return new VariableDefinition(
            VariableHandle.FromRowId(rowId),
            row.Attributes,
            GetString(row.Name),
            row.Ordinal,
            row.Container,
            row.Type,
            row.ConstantValue,
            this
        );
    }

    public ParameterOwner GetFunctionOrAttribute(ParameterOwnerHandle handle)
    {
        return handle switch
        {
            TypeDefHandle type => GetTypeDef(type),
            FunctionHandle function => GetFunction(function),
            PropertyHandle property => GetProperty(property),
        };
    }

    public int FunctionCount => _functions.Count;

    public FunctionDefinition GetFunction(FunctionHandle handle)
    {
        return _functions.GetRow(handle.Id);
    }

    private FunctionDefinition CreateFunction(int rowId, in FunctionRow row)
    {
        return new FunctionDefinition(
            FunctionHandle.FromRowId(rowId),
            row.Attributes,
            GetString(row.Name),
            row.Container,
            row.ReturnType,
            row.ReceiverType,
            row.LoweredReceiverType,
            this
        );
    }

    private readonly RegisteredLazy<FunctionContainerMap> _functionsByParent;
    public FunctionContainerMap FunctionsByParent => _functionsByParent.Value;

    public int ParameterCount => _parameters.Count;

    public ParameterDefinition GetParameter(ParameterHandle handle)
    {
        return _parameters.GetRow(handle.Id);
    }

    private ParameterDefinition CreateParameter(int rowId, in ParameterRow row)
    {
        return new ParameterDefinition(
            ParameterHandle.FromRowId(rowId),
            row.Attributes,
            GetString(row.Name),
            row.Container,
            row.Type,
            row.Ordinal,
            row.DefaultValue,
            this
        );
    }

    private readonly RegisteredLazy<ParameterContainerMap> _parametersByParent;
    public ParameterContainerMap ParametersByParent => _parametersByParent.Value;

    public int PropertyCount => _properties.Count;

    public PropertyDefinition GetProperty(PropertyHandle handle)
    {
        return _properties.GetRow(handle.Id);
    }

    public AssociatedSymbol GetAssociatedSymbol(AssociatedSymbolHandle handle)
    {
        return handle switch
        {
            FunctionHandle functionHandle => GetFunction(functionHandle),
            VariableHandle variableHandle => GetVariable(variableHandle),
        };
    }

    private PropertyDefinition CreateProperty(int rowId, in PropertyRow row)
    {
        return new PropertyDefinition(
            PropertyHandle.FromRowId(rowId),
            row.Attributes,
            GetString(row.Name),
            row.Type,
            row.Container,
            this
        );
    }

    private readonly RegisteredLazy<PropertyContainerMap> _propertiesByParent;
    public PropertyContainerMap PropertiesByParent => _propertiesByParent.Value;

    public EnumOrdinalDefinition GetEnumOrdinal(EnumOrdinalHandle handle)
    {
        return _enumOrdinals.GetRow(handle.Id);
    }

    private EnumOrdinalDefinition CreateEnumOrdinal(int rowId, in EnumOrdinalRow row)
    {
        return new EnumOrdinalDefinition(
            EnumOrdinalHandle.FromRowId(rowId),
            GetString(row.Name),
            row.Parent,
            row.Bits,
            this
        );
    }

    private readonly RegisteredLazy<EnumOrdinalMap> _ordinalsByParent;
    public EnumOrdinalMap OrdinalsByParent => _ordinalsByParent.Value;

    public AttributeHolderDefinition GetAttributeHolder(AttributeHolderHandle handle)
    {
        return handle switch
        {
            TypeDefHandle type => GetTypeDef(type),
            TypeParameterHandle typeParam => GetTypeParameter(typeParam),
            ConstantParameterHandle constantParam => GetConstantParameter(constantParam),
            VariableHandle variable => GetVariable(variable),
            FunctionHandle function => GetFunction(function),
            ParameterHandle param => GetParameter(param),
            EnumOrdinalHandle ordinal => GetEnumOrdinal(ordinal),
            PropertyHandle property => GetProperty(property),
        };
    }

    public int CustomAttributeCount => _customAttributes.Count;

    public CustomAttributeDefinition GetCustomAttribute(CustomAttributeHandle handle)
    {
        return _customAttributes.GetRow(handle.Id);
    }

    private CustomAttributeDefinition CreateCustomAttribute(int rowId, in CustomAttributeRow row)
    {
        return new CustomAttributeDefinition(row.Holder, row.Type, row.Arguments, this);
    }

    private readonly RegisteredLazy<CustomAttributeMap> _customAttributesByMember;
    public CustomAttributeMap CustomAttributesByMember => _customAttributesByMember.Value;

    public int LabelCount => _labels.Count;

    public LabelDefinition GetLabel(LabelHandle handle)
    {
        return _labels.GetRow(handle.Id);
    }

    private LabelDefinition CreateLabel(int rowId, in LabelRow row)
    {
        return new LabelDefinition(LabelHandle.FromRowId(rowId), GetString(row.Name), row.Function, this);
    }

    public int LocalVariableCount => _localVariables.Count;

    public LocalVariableDefinition GetLocalVariable(LocalVariableHandle handle)
    {
        return _localVariables.GetRow(handle.Id);
    }

    private LocalVariableDefinition CreateLocalVariable(int rowId, in LocalVariableRow row)
    {
        return new LocalVariableDefinition(
            LocalVariableHandle.FromRowId(rowId),
            GetString(row.Name),
            row.Type,
            row.Function,
            this
        );
    }

    internal FrozenDictionary<PropertyHandle, ImmutableArray<AssociatedSymbolHandle>> PropertyAssociations { get; }

    internal FrozenDictionary<AssociatedSymbolHandle, PropertyHandle> ReversePropertyAssociations { get; }

    public MethodImplementations MethodImplementations { get; }

    public PropertyImplementations PropertyImplementations { get; }

    public int VariableRefCount => _variableRefs.Count;

    public VariableReference GetVariableRef(VariableRefHandle handle)
    {
        return _variableRefs.GetRow(handle.Id);
    }

    private VariableReference CreateVariableRef(int rowId, in VariableReferenceRow row)
    {
        return new VariableReference(VariableRefHandle.FromRowId(rowId), GetString(row.Name), row.Container, this);
    }

    public VariableDescriptor GetVariableDescriptor(VariableDescriptorHandle handle)
    {
        return handle switch
        {
            VariableHandle h => GetVariable(h),
            VariableRefHandle h => GetVariableRef(h),
            LocalVariableHandle h => GetLocalVariable(h),
        };
    }

    public int FunctionRefCount => _functionRefs.Count;

    public FunctionReference GetFunctionRef(FunctionRefHandle handle)
    {
        return _functionRefs.GetRow(handle.Id);
    }

    private FunctionReference CreateFunctionRef(int rowId, in FunctionReferenceRow row)
    {
        return new FunctionReference(
            FunctionRefHandle.FromRowId(rowId),
            GetString(row.Name),
            row.Container,
            row.ReceiverQualifier,
            row.Parameters,
            this
        );
    }

    public int PropertyRefCount => _propertyRefs.Count;

    public PropertyReference GetPropertyRef(PropertyRefHandle handle)
    {
        return _propertyRefs.GetRow(handle.Id);
    }

    public FunctionDescriptor GetFunctionDescriptor(FunctionDescriptorHandle handle)
    {
        return handle switch
        {
            FunctionHandle h => GetFunction(h),
            FunctionRefHandle h => GetFunctionRef(h),
        };
    }

    private PropertyReference CreatePropertyRef(int rowId, in PropertyReferenceRow row)
    {
        return new PropertyReference(PropertyRefHandle.FromRowId(rowId), GetString(row.Name), row.Container, this);
    }

    public PropertyDescriptor GetPropertyDescriptor(PropertyDescriptorHandle handle)
    {
        return handle switch
        {
            PropertyHandle h => GetProperty(h),
            PropertyRefHandle h => GetPropertyRef(h),
        };
    }

    internal FrozenDictionary<VariableHandle, LooseExpressionHandle> VariableInitializerMapping { get; }

    public MetadataExpression GetLooseExpression(LooseExpressionHandle handle)
    {
        return _looseExpressions.GetValue(handle.Id);
    }

    internal FrozenDictionary<FunctionHandle, StatementBodyHandle> FunctionBodyMapping { get; }

    public MetadataStatement GetStatementBody(StatementBodyHandle handle)
    {
        return _statementBodies.GetValue(handle.Id);
    }

    public ConstantValue GetConstant(ConstantHandle handle)
    {
        return _constantsCache.GetOrAdd(
            handle,
            static (handle, assembly) =>
            {
                return handle switch
                {
                    StringHandle str => assembly.GetString(str),
                    BlobHandle blob => assembly.GetBlob<ConstantValue>(blob),
                    InlineConstHandle inline => inline.GetValue(),
                };
            },
            this
        );
    }

    private static FrozenDictionary<THandle, ImmutableArray<THandle>> CreateMemberMap<T, THandle>(ReadOnlySpan<T> rows)
        where T : unmanaged, INestedContainerRow<THandle>
        where THandle : unmanaged, ITableRowHandle<THandle>
    {
        return CreateMemberMap<T, THandle, THandle>(rows);
    }

    private static FrozenDictionary<TContainer, ImmutableArray<THandle>> CreateMemberMap<T, TContainer, THandle>(
        ReadOnlySpan<T> rows
    )
        where T : unmanaged, INestedContainerRow<TContainer>
        where THandle : unmanaged, ITableRowHandle<THandle>
        where TContainer : unmanaged
    {
        var builder = new Dictionary<TContainer, ImmutableArray<THandle>.Builder>();
        for (var i = 0; i < rows.Length; i++)
        {
            var handle = THandle.Create(i + 1);
            var parent = rows[i].Container;
            var innerBuilder = builder.GetOrAdd(parent, ImmutableArray.CreateBuilder<THandle>);
            innerBuilder.Add(handle);
        }

        return builder.ToFrozenDictionary(t => t.Key, t => t.Value.DrainToImmutable());
    }

    private static FrozenDictionary<TContainer, ImmutableArray<THandle>> CreateOrderedMemberMap<T, TContainer, THandle>(
        ReadOnlySpan<T> rows
    )
        where T : unmanaged, INestedContainerRow<TContainer>, IOrderedRow
        where THandle : unmanaged, ITableRowHandle<THandle>
        where TContainer : unmanaged
    {
        var builder = new Dictionary<TContainer, List<(int Ordinal, THandle Handle)>>();
        for (var i = 0; i < rows.Length; i++)
        {
            var handle = THandle.Create(i + 1);
            var parent = rows[i].Container;
            var innerBuilder = builder.GetOrAdd(parent, () => []);
            innerBuilder.Add((rows[i].Ordinal, handle));
        }

        return builder.ToFrozenDictionary(
            t => t.Key,
            t =>
            {
                t.Value.Sort(static (a, b) => a.Ordinal.CompareTo(b.Ordinal));
                return t.Value.Select(x => x.Handle).ToImmutableArray();
            }
        );
    }
}
