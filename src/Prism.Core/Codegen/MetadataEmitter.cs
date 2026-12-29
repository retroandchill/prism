// @file MetadataEmitter.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using Prism.BoundTree;
using Prism.Configuration;
using Prism.Mappers;
using Prism.Metadata;
using Prism.Metadata.Builders;
using Prism.Metadata.Symbols;
using Prism.Semantic;
using Prism.Symbols;
using Prism.Utils;
using IntegerConstant = Prism.Semantic.Constants.IntegerConstant;

namespace Prism.Codegen;

internal sealed class MetadataEmitter
{
    private readonly Compilation _compilation;
    private readonly AssemblyDefinitionBuilder _builder;

    private readonly Dictionary<AssemblySymbol, AssemblyReference> _assemblyRefs = [];
    private readonly Dictionary<NamespaceSymbol, NamespaceDefinitionBuilder> _namespaceDefs = [];
    private readonly Dictionary<NamespaceSymbol, NamespaceReference> _namespaceRefs = [];
    private readonly Dictionary<NamedTypeSymbol, TypeDefinitionBuilder> _typeDefs = [];
    private readonly Dictionary<TypeSymbol, TypeReference> _typeRefs = [];
    private readonly Dictionary<TypeSymbol, TypeSpecBuilder> _typeSpecs = [];
    private readonly Dictionary<TypeAliasSymbol, TypeAliasBuilder> _typeAliases = [];

    private readonly Dictionary<TypeParameterSymbol, TypeParameterDefinitionBuilder> _typeParams = [];
    private readonly Dictionary<ConstantParameterSymbol, ConstantParameterDefinitionBuilder> _constantParams = [];

    private readonly Dictionary<VariableSymbol, VariableDefinitionBuilder> _variables = [];

    private readonly Dictionary<FunctionSymbol, FunctionDefinitionBuilder> _functions = [];

    private readonly Dictionary<ParameterSymbol, ParameterDefinitionBuilder> _parameters = [];

    private readonly Dictionary<PropertySymbol, PropertyDefinitionBuilder> _properties = [];

    private readonly Dictionary<LabelSymbol, LabelDefinitionBuilder> _labels = [];
    private readonly Dictionary<VariableSymbol, LocalVariableDefinitionBuilder> _localVariables = [];

    private readonly Dictionary<VariableSymbol, VariableReference> _variableRefs = [];
    private readonly Dictionary<FunctionSymbol, FunctionReferenceBuilder> _functionRefs = [];
    private readonly Dictionary<PropertySymbol, PropertyReference> _propertyRefs = [];

    private readonly struct TrackedSymbols()
    {
        public List<NamespaceSymbol> Namespaces { get; } = [];
        public List<NamedTypeSymbol> Types { get; } = [];
        public List<TypeAliasSymbol> TypeAliases { get; } = [];
        public List<VariableSymbol> Variables { get; } = [];
        public List<FunctionSymbol> Functions { get; } = [];
        public List<PropertySymbol> Properties { get; } = [];
        public List<ParameterSymbol> Parameters { get; } = [];
        public List<EnumOrdinalSymbol> EnumOrdinals { get; } = [];
    }

    public MetadataEmitter(Compilation compilation)
    {
        _compilation = compilation;
        var assembly = compilation.Assembly;
        var assemblyIdentity = assembly.Identity;
        var targetInfo = new TargetInfo(
            compilation.Settings.Architecture,
            compilation.Settings.OperatingSystem,
            compilation.Settings.Toolchain
        );

        _builder = new AssemblyDefinitionBuilder(assemblyIdentity, targetInfo);
    }

    public async ValueTask EmitAsync(string fileName, CancellationToken cancellationToken)
    {
        var symbols = AddSymbols(cancellationToken);

        AddGenericConstraints(cancellationToken);
        AddImplementations(cancellationToken);

        AddBoundBodies(in symbols, cancellationToken);

        await using var file = File.Create(fileName);
        var definition = _builder.Build();
        await definition.WriteAsync(file, cancellationToken);
    }

    private TrackedSymbols AddSymbols(CancellationToken cancellationToken)
    {
        var trackedSymbols = new TrackedSymbols();

        foreach (var member in _compilation.Assembly.GlobalNamespace.GetMembers())
        {
            AddSymbol(member, in trackedSymbols, cancellationToken);
        }

        cancellationToken.ThrowIfCancellationRequested();
        foreach (var ns in trackedSymbols.Namespaces)
        {
            AddNamespaceDef(ns);
        }

        cancellationToken.ThrowIfCancellationRequested();
        foreach (var type in trackedSymbols.Types)
        {
            AddTypeDef(type);
        }

        cancellationToken.ThrowIfCancellationRequested();
        foreach (var type in trackedSymbols.TypeAliases)
        {
            GetOrAddTypeAlias(type);
        }

        // We need to do these last because these could be become cyclic, especially once generics get involved and
        // we start having recursive type definitions.
        cancellationToken.ThrowIfCancellationRequested();
        foreach (var (type, builder) in _typeDefs)
        {
            if (type is { IsEnum: true, EnumUnderlyingType: var underlyingType })
            {
                builder.BaseType = GetOrAddType(underlyingType);
            }

            foreach (var concept in type.Concepts)
            {
                builder.Concepts.Add(GetOrAddType(concept).Value);
            }

            if (type.IsGeneric)
            {
                AddGenericParameters(type.GenericParameters, builder);
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        foreach (var (alias, builder) in _typeAliases)
        {
            builder.AliasedType = GetOrAddType(alias.AliasedType).Value;
        }

        cancellationToken.ThrowIfCancellationRequested();
        foreach (var variable in trackedSymbols.Variables)
        {
            AddVariable(variable);
        }

        cancellationToken.ThrowIfCancellationRequested();
        foreach (var function in trackedSymbols.Functions)
        {
            AddFunction(function);
        }

        cancellationToken.ThrowIfCancellationRequested();
        foreach (var property in trackedSymbols.Properties)
        {
            AddProperty(property);
        }

        cancellationToken.ThrowIfCancellationRequested();
        foreach (var parameter in trackedSymbols.Parameters)
        {
            AddParameter(parameter);
        }

        cancellationToken.ThrowIfCancellationRequested();
        foreach (var ordinal in trackedSymbols.EnumOrdinals)
        {
            AddEnumOrdinal(ordinal);
        }

        return trackedSymbols;
    }

    private static void AddSymbol(Symbol symbol, in TrackedSymbols symbols, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        switch (symbol)
        {
            case NamespaceSymbol ns:
            {
                symbols.Namespaces.Add(ns);
                foreach (var member in ns.GetMembers())
                {
                    AddSymbol(member, in symbols, cancellationToken);
                }
                break;
            }
            case NamedTypeSymbol type:
            {
                symbols.Types.Add(type);
                foreach (var member in type.GetMembers())
                {
                    AddSymbol(member, in symbols, cancellationToken);
                }

                break;
            }
            case TypeAliasSymbol typeAlias:
                symbols.TypeAliases.Add(typeAlias);
                break;
            case VariableSymbol variable:
                symbols.Variables.Add(variable);
                break;
            case FunctionSymbol function:
                // We don't want to add global constructors to the metadata
                if (function.Kind == FunctionKind.GlobalConstructor)
                    return;

                symbols.Functions.Add(function);
                symbols.Parameters.AddRange(function.Parameters.AsSpan());
                break;
            case PropertySymbol property:
                symbols.Properties.Add(property);
                symbols.Parameters.AddRange(property.Parameters.AsSpan());
                break;
            case ParameterSymbol parameterSymbol:
                symbols.Parameters.Add(parameterSymbol);
                break;
            case EnumOrdinalSymbol ordinalSymbol:
                symbols.EnumOrdinals.Add(ordinalSymbol);
                break;
        }
    }

    private AssemblyReference GetOrAddAssemblyRef(AssemblySymbol assemblySymbol)
    {
        Debug.Assert(assemblySymbol != _compilation.Assembly);
        if (_assemblyRefs.TryGetValue(assemblySymbol, out var handle))
        {
            return handle;
        }

        handle = _builder.AddAssemblyReference(assemblySymbol.Identity);
        _assemblyRefs[assemblySymbol] = handle;
        return handle;
    }

    private void AddNamespaceDef(NamespaceSymbol namespaceSymbol)
    {
        var parent = _builder.GlobalNamespace;
        if (namespaceSymbol.ContainingNamespace is { IsGlobal: false } containing)
        {
            parent = _namespaceDefs[containing];
        }

        var handle = parent.AddNestedNamespace(namespaceSymbol.Name);
        _namespaceDefs[namespaceSymbol] = handle;
    }

    private NamespaceReference GetOrAddNamespaceRef(NamespaceSymbol namespaceSymbol)
    {
        var compilationNamespace = _compilation.GetCompilationNamespace(namespaceSymbol);
        Debug.Assert(compilationNamespace is not null);
        if (_namespaceRefs.TryGetValue(compilationNamespace, out var handle))
        {
            return handle;
        }

        NamespaceOrAssemblyReference parent;
        if (compilationNamespace.ContainingNamespace is { IsGlobal: false } containing)
        {
            parent = GetOrAddNamespaceRef(containing);
        }
        else if (compilationNamespace.ContainingAssembly is { } assembly)
        {
            parent = GetOrAddAssemblyRef(assembly);
        }
        else
        {
            throw new InvalidOperationException("Namespace or assembly reference not found.");
        }

        handle = _builder.AddNamespaceReference(namespaceSymbol.Name, parent);
        _namespaceRefs[compilationNamespace] = handle;
        return handle;
    }

    private TypeDefinitionBuilder AddTypeDef(NamedTypeSymbol namedTypeSymbol)
    {
        if (_typeDefs.TryGetValue(namedTypeSymbol, out var typeHandle))
        {
            return typeHandle;
        }

        var parent = GetContainerDef(namedTypeSymbol);
        var type = parent.AddType(namedTypeSymbol.Name);
        type.Kind = namedTypeSymbol.Kind;
        type.Accessibility = namedTypeSymbol.DeclaredAccessibility;
        type.SpecialType = namedTypeSymbol.SpecialType;
        _typeDefs.Add(namedTypeSymbol, type);
        AddCustomAttributes(namedTypeSymbol, type);
        return type;
    }

    private MemberContainerDefinitionBuilder GetContainerDef(Symbol symbol)
    {
        if (symbol.ContainingType is { } containingType)
        {
            return _typeDefs[containingType];
        }

        if (symbol.ContainingNamespace is { IsGlobal: false } containing)
        {
            return _namespaceDefs[containing];
        }

        return _builder.GlobalNamespace;
    }

    [return: NotNullIfNotNull(nameof(typeSymbol))]
    public TypeDescriptorBuilder? GetOrAddType(TypeSymbol? typeSymbol)
    {
        if (typeSymbol is null)
            return null;

        return typeSymbol switch
        {
            NamedTypeSymbol namedTypeSymbol => GetOrAddNamedType(namedTypeSymbol),
            TypeAliasSymbol typeAlias => GetOrAddTypeAlias(typeAlias),
            TypeParameterSymbol typeParameter => GetOrAddTypeParameter(typeParameter),
            _ => GetOrAddTypeSpec(typeSymbol),
        };
    }

    private TypeDescriptorBuilder GetOrAddNamedType(NamedTypeSymbol namedTypeSymbol)
    {
        var assembly = namedTypeSymbol.ContainingAssembly;
        Debug.Assert(assembly is not null);
        if (assembly == _compilation.Assembly)
            return AddTypeDef(namedTypeSymbol);

        return GetOrAddTypeReference(namedTypeSymbol);
    }

    private TypeReference GetOrAddTypeReference(NamedTypeSymbol namedTypeSymbol)
    {
        if (_typeRefs.TryGetValue(namedTypeSymbol, out var reference))
            return reference;

        var container = GetContainerRef(namedTypeSymbol);
        reference = _builder.AddTypeReference(namedTypeSymbol.Name, container);
        _typeRefs.TryAdd(namedTypeSymbol, reference);
        return reference;
    }

    private TypeSpecBuilder GetOrAddTypeSpec(TypeSymbol symbol)
    {
        if (_typeSpecs.TryGetValue(symbol, out var typeSpec))
            return typeSpec;

        typeSpec = symbol switch
        {
            ArrayTypeSymbol array => _builder.AddArrayType(GetOrAddType(array.ElementType).Value),
            ReferenceTypeSymbol reference => _builder.AddReferenceType(
                GetOrAddType(reference.ReferencedType).Value,
                reference.IsMutable
            ),
            NullableTypeSymbol nullable => _builder.AddNullableType(GetOrAddType(nullable.ElementType).Value),
            NamedTypeSymbol or TypeAliasSymbol or TypeParameterSymbol => throw new InvalidOperationException(
                "This should already have been handled above"
            ),
        };
        _typeSpecs.Add(symbol, typeSpec);
        return typeSpec;
    }

    private TypeAliasBuilder GetOrAddTypeAlias(TypeAliasSymbol typeAlias)
    {
        if (_typeAliases.TryGetValue(typeAlias, out var value))
            return value;

        var container = GetContainerDef(typeAlias);
        var typeAliasBuilder = container.AddTypeAlias(typeAlias.Name);
        typeAliasBuilder.Accessibility = typeAlias.DeclaredAccessibility;
        typeAliasBuilder.IsFileLocal = typeAlias.IsFileLocal;
        _typeAliases.Add(typeAlias, typeAliasBuilder);
        return typeAliasBuilder;
    }

    private void AddGenericParameters(
        ImmutableArray<GenericParameterSymbol> genericParameters,
        IGenericContainerDefinitionBuilder builder
    )
    {
        var constants = new List<(ConstantParameterSymbol, ConstantParameterDefinitionBuilder)>();
        foreach (var genericParameter in genericParameters)
        {
            switch (genericParameter)
            {
                case TypeParameterSymbol typeParam:
                {
                    var typeParameterBuilder = builder.AddTypeParameter(typeParam.Name);
                    _typeParams.Add(typeParam, typeParameterBuilder);
                    break;
                }
                case ConstantParameterSymbol constantParam:
                {
                    var constantParameterBuilder = builder.AddConstantParameter(constantParam.Name);
                    _constantParams.Add(constantParam, constantParameterBuilder);
                    constants.Add((constantParam, constantParameterBuilder));
                    break;
                }
            }
        }

        // We need to defer the constant generic parameter type resolution until after we've added all the type,
        // just in case a constant generic parameter type references a type parameter on the same function.
        foreach (var (symbol, constant) in constants)
        {
            constant.Type = GetOrAddType(symbol.Type).Value;
        }
    }

    private TypeParameterDefinitionBuilder GetOrAddTypeParameter(TypeParameterSymbol symbol)
    {
        return symbol.ContainingAssembly == _compilation.Assembly
            ? _typeParams[symbol]
            : throw new InvalidOperationException("We don't have a way to reference foreign generic parameters yet");
    }

    public ConstantParameterDefinitionBuilder GetOrAddConstantParameter(ConstantParameterSymbol symbol)
    {
        return symbol.ContainingAssembly == _compilation.Assembly
            ? _constantParams[symbol]
            : throw new InvalidOperationException("We don't have a way to reference foreign generic parameters yet");
    }

    private MemberContainerReference GetContainerRef(Symbol symbol)
    {
        if (symbol.ContainingType is { } containingType)
        {
            return GetOrAddTypeReference(containingType);
        }

        if (symbol.ContainingNamespace is { IsGlobal: false } containing)
        {
            return GetOrAddNamespaceRef(containing);
        }

        if (symbol.ContainingAssembly is { } containingAssembly)
        {
            return GetOrAddAssemblyRef(containingAssembly);
        }

        throw new InvalidOperationException($"Could not find container for symbol {symbol}");
    }

    private void AddVariable(VariableSymbol variableSymbol)
    {
        var type = GetOrAddType(variableSymbol.Type).Value;
        var container = GetContainerDef(variableSymbol);
        var variable = container.AddVariable(variableSymbol.Name, type);
        variable.ConstantValue = variableSymbol.ConstantValue;
        variable.Accessibility = variableSymbol.DeclaredAccessibility;
        variable.IsFileLocal = variableSymbol.IsFileLocal;
        _variables.Add(variableSymbol, variable);
        AddCustomAttributes(variableSymbol, variable);
    }

    public VariableDescriptorBuilder GetOrAddVariable(VariableSymbol variableSymbol)
    {
        if (variableSymbol.IsLocal)
        {
            return GetOrAddLocalVariable(variableSymbol);
        }

        if (variableSymbol.ContainingAssembly == _compilation.Assembly)
        {
            return _variables[variableSymbol];
        }

        return _variableRefs.GetOrAdd(
            variableSymbol,
            static (symbol, @this) =>
            {
                var container = @this.GetContainerRef(symbol);
                return @this._builder.AddVariableReference(symbol.Name, container);
            },
            this
        );
    }

    private void AddFunction(FunctionSymbol functionSymbol)
    {
        var container = GetContainerDef(functionSymbol);
        var function = container.AddFunction(functionSymbol.Name);
        _functions.Add(functionSymbol, function);
        AddGenericParameters(functionSymbol.GenericParameters, function);
        function.ReturnType = GetOrAddType(functionSymbol.ReturnType).Value;
        function.ReceiverType = GetOrAddType(functionSymbol.ReceiverType);
        function.LoweredReceiverType = GetOrAddType(functionSymbol.LoweredReceiverType);
        function.ReceiverQualifier = functionSymbol.ReceiverQualifier;
        function.Accessibility = functionSymbol.DeclaredAccessibility;
        function.IsExtern = function.IsExtern;
        function.IsFileLocal = functionSymbol.IsFileLocal;
        function.Kind = functionSymbol.Kind;
        function.IsDefaultDefined = functionSymbol.IsDefaultDefined;
        AddCustomAttributes(functionSymbol, function);
    }

    public FunctionDescriptorBuilder GetOrAddFunction(FunctionSymbol functionSymbol)
    {
        if (functionSymbol.ContainingAssembly == _compilation.Assembly)
        {
            return _functions[functionSymbol];
        }

        return _functionRefs.GetOrAdd(
            functionSymbol,
            static (symbol, @this) =>
            {
                var container = @this.GetContainerRef(symbol);
                var functionRef = @this._builder.AddFunctionReference(symbol.Name, container);
                functionRef.ReceiverQualifier = symbol.ReceiverQualifier;
                functionRef.Parameters = [.. symbol.ParameterTypes.Select(t => @this.GetOrAddType(t).Value)];
                return functionRef;
            },
            this
        );
    }

    private void AddProperty(PropertySymbol propertySymbol)
    {
        var container = GetContainerDef(propertySymbol);
        var type = GetOrAddType(propertySymbol.Type).Value;
        var property = container.AddProperty(propertySymbol.Name, type);
        _properties.Add(propertySymbol, property);
        property.Accessibility = propertySymbol.DeclaredAccessibility;
        property.IsFileLocal = propertySymbol.IsFileLocal;
        property.IsIndexer = propertySymbol.IsIndexer;
        property.IsStatic = propertySymbol.IsStatic;
        foreach (var method in propertySymbol.GetMethods)
        {
            property.AddGetMethod(_functions[method]);
        }
        property.SetMethod = propertySymbol.SetMethod is not null ? _functions[propertySymbol.SetMethod] : null;
        property.BackingField = propertySymbol.BackingField is not null
            ? _variables[propertySymbol.BackingField]
            : null;
        AddCustomAttributes(propertySymbol, property);
    }

    public PropertyDescriptorBuilder GetOrAddProperty(PropertySymbol propertySymbol)
    {
        if (propertySymbol.ContainingAssembly == _compilation.Assembly)
        {
            return _properties[propertySymbol];
        }

        return _propertyRefs.GetOrAdd(
            propertySymbol,
            static (symbol, @this) =>
            {
                var container = @this.GetContainerRef(symbol);
                return @this._builder.AddPropertyReference(symbol.Name, container);
            },
            this
        );
    }

    private void AddParameter(ParameterSymbol parameterSymbol)
    {
        var type = GetOrAddType(parameterSymbol.Type).Value;
        ParameterOwnerBuilder owner;
        if (parameterSymbol.ContainingFunction is { } func)
        {
            owner = _functions[func];
        }
        else
        {
            var containingType = parameterSymbol.ContainingType;
            Debug.Assert(containingType is not null);
            owner = _typeDefs[containingType];
        }

        var parameter = owner.AddParameter(parameterSymbol.Name, type);
        parameter.DefaultValue = parameterSymbol.DefaultValue?.ToMetadata();
        _parameters.Add(parameterSymbol, parameter);
        AddCustomAttributes(parameterSymbol, parameter);
    }

    public ParameterDefinitionBuilder GetParameter(ParameterSymbol parameterSymbol)
    {
        return _parameters[parameterSymbol];
    }

    public LabelDefinitionBuilder GetOrAddLabel(LabelSymbol label)
    {
        return _labels.GetOrAdd(
            label,
            static (label, @this) =>
            {
                var function = @this._functions[label.ContainingFunction];
                return function.AddLabel(label.Name);
            },
            this
        );
    }

    public LocalVariableDefinitionBuilder GetOrAddLocalVariable(VariableSymbol variable)
    {
        Debug.Assert(variable.IsLocal);
        return _localVariables.GetOrAdd(
            variable,
            static (variable, @this) =>
            {
                var containingFunction = variable.ContainingFunction;
                Debug.Assert(containingFunction is not null);
                var function = @this._functions[containingFunction];

                return function.AddLocalVariable(variable.Name, @this.GetOrAddType(variable.Type).Value);
            },
            this
        );
    }

    private void AddEnumOrdinal(EnumOrdinalSymbol ordinalSymbol)
    {
        var owner = _typeDefs[ordinalSymbol.ContainingType.RequireNonNull()];
        if (ordinalSymbol.Value is not IntegerConstant integerConstant)
            throw new InvalidOperationException("Enum ordinal value must be an integer constant");

        var bits = (ulong)integerConstant.RawValue;
        var ordinal = owner.AddEnumOrdinal(ordinalSymbol.Name, bits);
        AddCustomAttributes(ordinalSymbol, ordinal);
    }

    private void AddCustomAttributes(Symbol symbol, IAttributeHolderDefinitionBuilder owner)
    {
        var attributes = symbol.GetAttributes();
        if (attributes.IsEmpty)
            return;

        foreach (var attribute in attributes)
        {
            var type = GetOrAddType(attribute.Attribute).Value;
            var attributeBuilder = owner.AddCustomAttribute(type);
            foreach (var (_, value) in attribute.Arguments)
            {
                attributeBuilder.Arguments.Add(value);
            }
        }
    }

    private void AddGenericConstraints(CancellationToken cancellationToken)
    {
        foreach (var (symbol, builder) in _typeParams)
        {
            cancellationToken.ThrowIfCancellationRequested();
            builder.ConstraintTypes.AddRange(symbol.ConstraintTypes.Select(x => GetOrAddType(x).Value));
        }
    }

    private void AddImplementations(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        foreach (var (type, builder) in _typeDefs)
        {
            var implementations = type.GetConceptImplementations() ?? ConceptImplementations.Empty;
            foreach (var (original, implementor) in implementations.Methods)
            {
                var originalBuilder = GetOrAddFunction(original);
                var implementorBuilder = _functions[implementor];
                builder.MethodImplementations.Add(originalBuilder, implementorBuilder);
            }

            foreach (var (original, implementor) in implementations.Properties)
            {
                var originalBuilder = GetOrAddProperty(original);
                var implementorBuilder = _properties[implementor];
                builder.PropertyImplementations.Add(originalBuilder, implementorBuilder);
            }
        }
    }

    private void AddBoundBodies(in TrackedSymbols symbols, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var mapper = new BoundNodeMetadataMapper(this);
        foreach (var (symbol, builder) in _typeSpecs)
        {
            if (symbol is not ArrayTypeSymbol arrayType)
                continue;

            var arrayBuilder = (ArrayTypeBuilder)builder;
            arrayBuilder.Size = arrayType.Size switch
            {
                null => default,
                ulong resolved => resolved,
                BoundExpression expr => mapper.Map(expr),
                ConstantParameterSymbol constant => GetOrAddConstantParameter(constant),
                IUnevaluatedExpression => throw new InvalidOperationException("Unknown unevaluated expression"),
            };
        }

        foreach (var variable in symbols.Variables.Where(v => v.IsInstance))
        {
            var boundInitializer = variable.GetBoundInitializer(cancellationToken);
            if (!boundInitializer.HasInitializer)
                continue;

            var mapped = mapper.Map(boundInitializer.Initializer);

            var variableBuilder = _variables[variable];
            variableBuilder.Initializer = mapped;
        }

        foreach (var function in symbols.Functions)
        {
            if (function.InliningMode is not null)
                continue;

            var boundBody = function.GetBoundBody(cancellationToken);
            if (!boundBody.HasBody)
                continue;

            var mapped = mapper.Map(boundBody.Body);

            var functionBuilder = _functions[function];
            functionBuilder.Body = mapped;
        }
    }
}
