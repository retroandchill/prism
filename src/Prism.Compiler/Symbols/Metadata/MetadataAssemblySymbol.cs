using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Prism.BoundTree;
using Prism.Compiler.Binding;
using Prism.Compiler.FlowAnalysis;
using Prism.Compiler.Mappers;
using Prism.Compiler.References;
using Prism.Compiler.Semantic;
using Prism.Configuration;
using Prism.Metadata;
using Prism.Metadata.BoundTree;
using Prism.Metadata.Symbols;
using Prism.Semantic;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;
using Prism.Utils;
using ZLinq;

namespace Prism.Compiler.Symbols.Metadata;

internal sealed class MetadataAssemblySymbol : IAttributeSearchAssemblyData, ILocatableSymbolData, ISemanticContext
{
    private readonly ConcurrentDictionary<AssemblyReference, AssemblySymbol> _referencedAssemblySymbols = new();
    private readonly ConcurrentDictionary<NamespaceDefinition, MetadataNamespaceSymbol> _ownedNamespaces = new();
    private readonly ConcurrentDictionary<TypeDefinition, MetadataNamedTypeSymbol> _ownedNamedTypes = new();

    private readonly ConcurrentDictionary<TypeAlias, MetadataTypeAliasSymbol> _ownedTypeAliases = new();

    private readonly ConcurrentDictionary<
        GenericParameterDefinition,
        MetadataGenericParameterSymbol
    > _ownedGenericParameters = new();

    private readonly ConcurrentDictionary<NamespaceReference, NamespaceSymbol> _referencedNamespaces = new();
    private readonly ConcurrentDictionary<TypeReference, NamedTypeSymbol> _referencedTypes = new();

    private readonly ConcurrentDictionary<TypeSpecification, TypeSymbol> _referencedTypesSpecifications = new();

    private readonly ConcurrentDictionary<VariableDefinition, MetadataVariableSymbol> _ownedVariables = new();
    private readonly ConcurrentDictionary<FunctionDefinition, MetadataFunctionSymbol> _ownedFunctions = new();
    private readonly ConcurrentDictionary<ParameterDefinition, MetadataParameterSymbol> _ownedParameters = new();
    private readonly ConcurrentDictionary<PropertyDefinition, MetadataPropertySymbol> _ownedProperties = new();
    private readonly ConcurrentDictionary<EnumOrdinalDefinition, MetadataEnumOrdinalSymbol> _ownedEnumOrdinals = new();
    private readonly ConcurrentDictionary<LocalVariableDefinition, MetadataLocalVariableSymbol> _localVariables = new();
    private readonly ConcurrentDictionary<LabelDefinition, MetadataLabelSymbol> _labels = new();

    private readonly ConcurrentDictionary<VariableReference, VariableSymbol> _referencedVariables = new();
    private readonly ConcurrentDictionary<FunctionReference, FunctionSymbol> _referencedFunctions = new();
    private readonly ConcurrentDictionary<PropertyReference, PropertySymbol> _referencedProperties = new();

    private readonly AssemblyDefinition _definition;
    private readonly ReferenceManager _referenceManager;
    private readonly MetadataBoundNodeMapper _mapper;
    private readonly DeclaredSymbolLocator _declaredSymbolLocator;

    public MetadataAssemblySymbol(AssemblyDefinition definition, ReferenceManager referenceManager)
    {
        _definition = definition;
        _referenceManager = referenceManager;
        PublicSymbol = new AssemblySymbol(this);
        _mapper = new MetadataBoundNodeMapper(this);
        _declaredSymbolLocator = new DeclaredSymbolLocator(PublicSymbol);
    }

    public AssemblySymbol PublicSymbol { get; }
    Symbol ISymbolData.PublicSymbol => PublicSymbol;

    public string Name => _definition.Identity.Name;

    public Symbol? ContainingSymbol => null;

    public ImmutableArray<Location> Locations
    {
        get
        {
            if (!field.IsDefault)
                return field;

            ImmutableInterlocked.InterlockedInitialize(ref field, [new MetadataLocation(PublicSymbol)]);
            return field;
        }
    }

    public AssemblyIdentity Identity => _definition.Identity;
    public TargetInfo TargetInfo => _definition.TargetInfo;

    public AssemblySymbol StandardLibrary
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this => @this.ComputeStandardLibrary()); }
    }

    private AssemblySymbol ComputeStandardLibrary()
    {
        if (Name == CommonNames.StdLib)
            return PublicSymbol;

        return References
            .UnifiedAssemblies.Select(a => a.TargetAssembly)
            .FirstOrDefault(a => a.Name == CommonNames.StdLib)
            ?? new MissingAssemblySymbol(new AssemblyIdentity(CommonNames.StdLib), TargetInfo).PublicSymbol;
    }

    public AssemblyReferences References
    {
        get
        {
            return LazyComputation.LazyCompute(ref field, this, static @this =>
                @this._referenceManager.ResolveAssemblyReference(@this._definition.ReferencedAssemblies)
            );
        }
    }

    public NamespaceSymbol GlobalNamespace
    {
        get
        {
            if (field is not null)
            {
                return field;
            }

            Interlocked.CompareExchange(ref field, GetOrAddNamespace(_definition.GlobalNamespace), null);

            return field;
        }
    }

    public NamedTypeSymbol GetDeclaredSpecialType(SpecialType specialType)
    {
        return _declaredSymbolLocator.GetDeclaredSpecialType(specialType);
    }

    public NamedTypeSymbol? GetDeclaredWellKnownAttributeType(WellKnownAttribute attribute)
    {
        return _declaredSymbolLocator.GetWellKnownAttribute(attribute);
    }

    internal NamespaceSymbol GetOrAddNamespace(NamespaceDefinition ns)
    {
        return _ownedNamespaces
            .GetOrAdd(ns, static (d, @this) => new MetadataNamespaceSymbol(d, @this), this)
            .PublicSymbol;
    }

    internal NamedTypeSymbol GetOrAddType(TypeDefinition type)
    {
        return _ownedNamedTypes
            .GetOrAdd(type, static (d, @this) => new MetadataNamedTypeSymbol(d, @this), this)
            .PublicSymbol;
    }

    internal TypeAliasSymbol GetOrAddTypeAlias(TypeAlias typeAlias)
    {
        return _ownedTypeAliases
            .GetOrAdd(typeAlias, static (d, @this) => new MetadataTypeAliasSymbol(d, @this), this)
            .PublicSymbol;
    }

    internal MemberContainerSymbol GetOrAddMemberContainer(MemberContainerDefinition container)
    {
        return container switch
        {
            NamespaceDefinition ns => GetOrAddNamespace(ns),
            TypeDefinition type => GetOrAddType(type),
        };
    }

    internal TypeSymbol GetReferencedType(TypeDescriptor descriptor)
    {
        return descriptor switch
        {
            TypeDefinition def => GetOrAddType(def),
            TypeReference reference => GetReferencedType(reference),
            TypeSpecification specification => GetReferencedTypeSpecification(specification),
            TypeAlias alias => GetOrAddTypeAlias(alias),
            TypeParameterDefinition param => (TypeParameterSymbol)GetOrAddGenericParameter(param),
        };
    }

    private NamedTypeSymbol GetReferencedType(TypeReference descriptor)
    {
        return _referencedTypes.GetOrAdd(
            descriptor,
            static (d, @this) =>
            {
                var container = @this.GetContainer(d.Parent);
                return container.GetMembers(d.Name).AsValueEnumerable().OfType<NamedTypeSymbol>().Single();
            },
            this
        );
    }

    internal GenericParameterSymbol GetOrAddGenericParameter(GenericParameterDefinition definition)
    {
        return _ownedGenericParameters
            .GetOrAdd(
                definition,
                static (definition, @this) =>
                {
                    return definition switch
                    {
                        TypeParameterDefinition type => new MetadataTypeParameterSymbol(type, @this),
                        ConstantParameterDefinition constant => new MetadataConstantParameterSymbol(constant, @this),
                    };
                },
                this
            )
            .PublicSymbol;
    }

    internal Symbol GetGenericContainer(GenericContainerDefinition definition)
    {
        return definition switch
        {
            FunctionDefinition function => GetOrAddFunction(function),
            TypeDefinition type => GetOrAddType(type),
        };
    }

    private MemberContainerSymbol GetContainer(MemberContainerReference reference)
    {
        return reference switch
        {
            AssemblyReference asm => GetReferencedAssembly(asm).GlobalNamespace,
            NamespaceReference ns => GetReferencedNamespace(ns),
            TypeReference type => GetReferencedType(type),
        };
    }

    private NamespaceSymbol GetReferencedNamespace(NamespaceReference reference)
    {
        return _referencedNamespaces.GetOrAdd(
            reference,
            static (d, @this) =>
            {
                var container = @this.GetContainer(d.Parent);
                return container.GetMembers(d.Name).AsValueEnumerable().OfType<NamespaceSymbol>().Single();
            },
            this
        );
    }

    private AssemblySymbol GetReferencedAssembly(AssemblyReference reference)
    {
        return _referencedAssemblySymbols.GetOrAdd(
            reference,
            static (_, ctx) =>
            {
                var (@this, reference) = ctx;
                return @this
                    .References.UnifiedAssemblies.Single(u => u.OriginalReference == reference.Identity)
                    .TargetAssembly;
            },
            (this, reference)
        );
    }

    private TypeSymbol GetReferencedTypeSpecification(TypeSpecification specification)
    {
        return _referencedTypesSpecifications.GetOrAdd(
            specification,
            static (d, @this) =>
            {
                return d switch
                {
                    ArrayTypeSpecification array => new ArrayTypeSymbol(
                        @this.GetReferencedType(array.ElementType),
                        @this.GetArraySize(array.Size)
                    ),
                    ReferenceTypeSpecification reference => new ReferenceTypeSymbol(
                        @this.PublicSymbol,
                        @this.GetReferencedType(reference.ElementType),
                        reference.IsMutable
                    ),
                    NullableTypeSpecification nullable => new NullableTypeSymbol(
                        @this.GetReferencedType(nullable.ElementType)
                    ),
                };
            },
            this
        );
    }

    private ArraySize GetArraySize(ArraySizeSpec spec)
    {
        return spec switch
        {
            null => default,
            ulong resolved => resolved,
            ConstantParameterDefinition constant => (ConstantParameterSymbol)GetOrAddGenericParameter(constant),
            MetadataExpression expression => _mapper.Map(expression),
        };
    }

    internal VariableSymbol GetOrAddVariable(VariableDefinition variable)
    {
        return _ownedVariables
            .GetOrAdd(variable, static (d, @this) => new MetadataVariableSymbol(d, @this), this)
            .PublicSymbol;
    }

    internal VariableSymbol GetReferencedVariable(VariableDescriptor descriptor)
    {
        return descriptor switch
        {
            VariableDefinition variable => GetOrAddVariable(variable),
            VariableReference reference => GetReferencedVariable(reference),
            LocalVariableDefinition local => GetOrAddLocalVariable(local),
        };
    }

    private VariableSymbol GetReferencedVariable(VariableReference reference)
    {
        return _referencedVariables.GetOrAdd(
            reference,
            static (d, @this) =>
            {
                var container = @this.GetContainer(d.Parent);
                return container.GetMembers(d.Name).AsValueEnumerable().OfType<VariableSymbol>().Single();
            },
            this
        );
    }

    public VariableSymbol GetOrAddLocalVariable(LocalVariableDefinition definition)
    {
        return _localVariables
            .GetOrAdd(definition, static (d, @this) => new MetadataLocalVariableSymbol(d, @this), this)
            .PublicSymbol;
    }

    internal FunctionSymbol GetOrAddFunction(FunctionDefinition function)
    {
        return _ownedFunctions
            .GetOrAdd(function, static (d, @this) => new MetadataFunctionSymbol(d, @this), this)
            .PublicSymbol;
    }

    internal FunctionSymbol GetReferencedFunction(FunctionDescriptor function)
    {
        return function switch
        {
            FunctionDefinition definition => GetOrAddFunction(definition),
            FunctionReference reference => GetReferencedFunction(reference),
        };
    }

    private FunctionSymbol GetReferencedFunction(FunctionReference reference)
    {
        return _referencedFunctions.GetOrAdd(
            reference,
            static (d, @this) =>
            {
                var parameterTypes = d.Parameters.Select(@this.GetReferencedType).ToImmutableArray();
                var container = @this.GetContainer(d.Parent);
                return container
                    .GetMembers(d.Name)
                    .AsValueEnumerable()
                    .OfType<FunctionSymbol>()
                    .Single(f =>
                        f.ReceiverQualifier == d.ReceiverQualifier && f.ParameterTypes.SequenceEqual(parameterTypes)
                    );
            },
            this
        );
    }

    internal Symbol GetParameterOwner(ParameterOwner attribute)
    {
        return attribute switch
        {
            FunctionDefinition function => GetOrAddFunction(function),
            TypeDefinition type => GetOrAddType(type),
            PropertyDefinition property => GetOrAddProperty(property),
        };
    }

    internal ParameterSymbol GetOrAddParameter(ParameterDefinition parameter)
    {
        return _ownedParameters
            .GetOrAdd(parameter, static (d, @this) => new MetadataParameterSymbol(d, @this), this)
            .PublicSymbol;
    }

    internal PropertySymbol GetOrAddProperty(PropertyDefinition property)
    {
        return _ownedProperties
            .GetOrAdd(property, static (d, @this) => new MetadataPropertySymbol(d, @this), this)
            .PublicSymbol;
    }

    internal PropertySymbol GetReferencedProperty(PropertyDescriptor property)
    {
        return property switch
        {
            PropertyDefinition def => GetOrAddProperty(def),
            PropertyReference reference => GetReferencedProperty(reference),
        };
    }

    private PropertySymbol GetReferencedProperty(PropertyReference reference)
    {
        return _referencedProperties.GetOrAdd(
            reference,
            static (d, @this) =>
            {
                var container = @this.GetContainer(d.Parent);
                return container.GetMembers<PropertySymbol>(d.Name).AsValueEnumerable().Single();
            },
            this
        );
    }

    internal EnumOrdinalSymbol GetOrAddEnumOrdinal(EnumOrdinalDefinition parameter)
    {
        return _ownedEnumOrdinals
            .GetOrAdd(parameter, static (d, @this) => new MetadataEnumOrdinalSymbol(d, @this), this)
            .PublicSymbol;
    }

    internal ImmutableArray<AttributeData> GetAttributes(IAttributeHolderDefinition holder)
    {
        var attributes = holder.CustomAttributes;

        if (attributes.IsEmpty)
            return [];

        var data = new AttributeData[attributes.Length];
        foreach (var (i, attribute) in attributes.AsValueEnumerable().Index())
        {
            var attributeType = GetReferencedType(attribute.Type);
            var unwrapped = (NamedTypeSymbol)attributeType.UnwrapTypeAlias();
            Debug.Assert(unwrapped.Kind == NamedTypeKind.Attribute);
            var parameters = unwrapped.AttributeParameters;

            Debug.Assert(parameters.Length == attribute.Arguments.Length);
            var arguments = parameters
                .AsValueEnumerable()
                .Zip(attribute.Arguments.AsValueEnumerable())
                .Select(t => new AttributeArgument(t.First, t.Second))
                .ToImmutableArray();

            data[i] = new AttributeData(attributeType, arguments);
        }

        return ImmutableCollectionsMarshal.AsImmutableArray(data);
    }

    internal LabelSymbol GetOrAddLabel(LabelDefinition definition)
    {
        return _labels
            .GetOrAdd(
                definition,
                static (definition, containingAssembly) => new MetadataLabelSymbol(definition, containingAssembly),
                this
            )
            .PublicSymbol;
    }

    internal BoundVariableInitializer GetBoundInitializer(VariableSymbol symbol, VariableDefinition variable)
    {
        if (variable.Initializer is null)
            return new BoundVariableInitializer(symbol, []);

        var expression = _mapper.Map(variable.Initializer);
        return new BoundVariableInitializer(symbol, expression, []);
    }

    internal BoundFunctionBody GetBoundBody(FunctionSymbol symbol, FunctionDefinition function)
    {
        if (function.Body is null)
            return new BoundFunctionBody(symbol, null, []);

        var body = _mapper.Map(function.Body);
        var analysis = FunctionAnalysisBuilder.Build(symbol, body, BindingContext.Discarded);
        return new BoundFunctionBody(symbol, null, body, analysis, []);
    }

    public PointerWidth PointerWidth => _definition.TargetInfo.Architecture.PointerWidth;

    NamedTypeSymbol ISemanticContext.GetSpecialType(SpecialType specialType)
    {
        return PublicSymbol.GetSpecialType(specialType);
    }
}
