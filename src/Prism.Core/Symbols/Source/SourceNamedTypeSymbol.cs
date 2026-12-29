// @file SourceNamedTypeSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Prism.Binding;
using Prism.Declarations;
using Prism.Diagnostics;
using Prism.Semantic;
using Prism.Symbols.Synthesized;
using Prism.Syntax;
using Prism.Utils;
using Singulink.Enums;
using ZLinq;
using ConstantValue = Prism.Semantic.Constants.ConstantValue;

namespace Prism.Symbols.Source;

internal sealed class SourceNamedTypeSymbol : NamedTypeSymbol
{
    private sealed class DeclaredBases
    {
        public required TypeSymbol? Base { get; init; }

        public required ImmutableArray<TypeSymbol> Concepts { get; init; }

        public static readonly DeclaredBases Empty = new() { Base = null, Concepts = ImmutableArray<TypeSymbol>.Empty };
    }

    private sealed class DeclaredMembers
    {
        public required ImmutableArray<VariableSymbol> Fields { get; init; }

        public required ImmutableArray<FunctionSymbol> Methods { get; init; }

        public required ImmutableArray<PropertySymbol> Properties { get; init; }

        public required ImmutableArray<TypeAliasSymbol> TypeAliases { get; init; }
    }

    private SymbolCompletionState _completionState;
    private ImmutableArray<Symbol> _members;
    private FrozenDictionary<string, ImmutableArray<Symbol>>? _nameToMembersMap;
    private readonly MergedTypeDeclaration _mergedDeclaration;
    private readonly DeclarationModifiers _modifiers;
    private ImmutableArray<AttributeData> _attributes;
    private ThreeState _isDefaultConstructible;
    private DeclaredMembers? _declaredMembers;
    private DeclaredBases? _declaredBases;
    private PublicationOnlyValue<WellKnownAttribute> _attributeType;
    private ConceptImplementations? _conceptImplementations;
    private readonly NamedTypeMemberCache _memberCache;
    private PublicationOnlyValue<TypeSizeKind> _sizeKind;
    private PublicationOnlyValue<SpecialOperationKind> _destructorKind;

    internal SourceNamedTypeSymbol(
        Compilation compilation,
        MergedTypeDeclaration mergedDeclaration,
        MemberContainerSymbol containingSymbol,
        BindingContext context
    )
    {
        DeclaringCompilation = compilation;
        _mergedDeclaration = mergedDeclaration;
        ContainingMemberContainer = containingSymbol;
        SpecialType = SpecialTypeFacts.FromMetadataName(mergedDeclaration.Name, containingSymbol as NamespaceSymbol);

        var modifiers = MakeModifiers(Kind, context);
        var access = modifiers & DeclarationModifiers.AccessibilityMask;
        if ((access & (access - 1)) != 0)
        {
            // If we have more than one accessibility modifier, we need to force it down to a single one
            if (modifiers.HasFlag(DeclarationModifiers.Partial))
            {
                context.Diagnostics?.Add(
                    Diagnostic.DifferentAccessibility(Locations[0], Locations[1..], Kind.ToString(), this)
                );
            }

            access &= ~(access - 1);
            modifiers &= ~DeclarationModifiers.AccessibilityMask;
            modifiers |= access;
        }
        _modifiers = modifiers;

        foreach (var singleDeclaration in _mergedDeclaration.Declarations)
        {
            context.Diagnostics?.AddRange(singleDeclaration.Diagnostics);
        }

        _memberCache = new NamedTypeMemberCache(this);
        foreach (var decl in _mergedDeclaration.Declarations)
        {
            DeclaringCompilation.CacheSymbol(decl.SyntaxReference.Syntax, this);
        }
    }

    internal override Compilation DeclaringCompilation { get; }
    public override AssemblySymbol ContainingAssembly => DeclaringCompilation.Assembly;

    private DeclarationModifiers MakeModifiers(NamedTypeKind kind, BindingContext context)
    {
        var allowedModifiers = DeclarationModifiers.AccessibilityMask | DeclarationModifiers.File;
        var defaultAccess = ContainingMemberContainer.GetDefaultMemberVisibility(ref allowedModifiers);

        switch (kind)
        {
            case NamedTypeKind.Class:
                allowedModifiers |=
                    DeclarationModifiers.Partial | DeclarationModifiers.Open | DeclarationModifiers.Abstract;
                break;
            case NamedTypeKind.Interface:
            case NamedTypeKind.Concept:
                allowedModifiers |= DeclarationModifiers.Partial;
                break;
            case NamedTypeKind.Enum:
                allowedModifiers |=
                    DeclarationModifiers.Partial | DeclarationModifiers.Open | DeclarationModifiers.Flags;
                break;
            case NamedTypeKind.Variant:
            case NamedTypeKind.Attribute:
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
        }

        var (mods, modifierErrors) = MakeAndCheckTypeModifiers(defaultAccess, allowedModifiers, context);

        if (!modifierErrors)
        {
            if (mods.HasAllFlags(DeclarationModifiers.Abstract | DeclarationModifiers.Open))
            {
                context.Diagnostics?.Add(Diagnostic.AbstractExplicitlyOpen(this.FirstLocation(), this));
            }

            if (mods.HasFlag(DeclarationModifiers.Closed))
            {
                if (mods.HasFlag(DeclarationModifiers.Open))
                    context.Diagnostics?.Add(Diagnostic.ClosedExplicitlyOpen(this.FirstLocation(), this));

                if (mods.HasFlag(DeclarationModifiers.Abstract))
                    context.Diagnostics?.Add(Diagnostic.ClosedExplicitlyAbstract(this.FirstLocation(), this));
            }
        }

        switch (kind)
        {
            case NamedTypeKind.Class:
                if (mods.HasFlag(DeclarationModifiers.Closed))
                    mods |= DeclarationModifiers.Abstract;

                if (mods.HasFlag(DeclarationModifiers.Abstract))
                    mods |= DeclarationModifiers.Open;
                break;
            case NamedTypeKind.Interface:
                mods |= DeclarationModifiers.Abstract | DeclarationModifiers.Open;
                break;
            case NamedTypeKind.Concept:
            case NamedTypeKind.Enum:
            case NamedTypeKind.Variant:
            case NamedTypeKind.Attribute:
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
        }

        return mods;
    }

    private (DeclarationModifiers, bool) MakeAndCheckTypeModifiers(
        DeclarationModifiers defaultAccess,
        DeclarationModifiers allowedModifiers,
        BindingContext context
    )
    {
        var modifierErrors = false;

        var result = DeclarationModifiers.None;
        var partCount = _mergedDeclaration.Declarations.Length;
        var missingPartial = false;

        foreach (var decl in _mergedDeclaration.Declarations)
        {
            var mods = decl.Modifiers;

            if (partCount > 1 && !mods.HasFlag(DeclarationModifiers.Partial))
            {
                missingPartial = true;
            }

            if (!modifierErrors)
            {
                (mods, modifierErrors) = ModifierUtils.CheckModifiers(
                    mods,
                    allowedModifiers,
                    decl.NameLocation,
                    context
                );

                if (!modifierErrors)
                {
                    modifierErrors = ModifierUtils.CheckAccessibility(mods, this, context, this.FirstLocation());
                }
            }

            result |= mods;
        }

        if (!result.HasAnyFlag(DeclarationModifiers.AccessibilityMask))
        {
            result |= defaultAccess;
        }
        else if (result.HasFlag(DeclarationModifiers.File))
        {
            context.Diagnostics?.Add(Diagnostic.FileNoExplicitAccessibility(this.FirstLocation()));
        }

        if (missingPartial)
        {
            if (!result.HasFlag(DeclarationModifiers.Partial))
            {
                switch (ContainingMemberContainer)
                {
                    case NamespaceSymbol ns:
                        foreach (var part in _mergedDeclaration.Declarations.AsValueEnumerable().Skip(1))
                        {
                            context.Diagnostics?.Add(
                                result.HasFlag(DeclarationModifiers.File)
                                    ? Diagnostic.FileLocalDuplicateInNS(part.NameLocation, Name, ns)
                                    : Diagnostic.DuplicateDeclarationInNS(part.NameLocation, Name, ns)
                            );
                            modifierErrors = true;
                        }
                        break;
                    case TypeSymbol type:
                        foreach (var part in _mergedDeclaration.Declarations.AsValueEnumerable().Skip(1))
                        {
                            if (type.Locations.Length == 1 || type.IsPartial)
                                context.Diagnostics?.Add(
                                    Diagnostic.DuplicateDeclarationInType(part.NameLocation, Name, type)
                                );
                            modifierErrors = true;
                        }
                        break;
                }
            }
        }

        return (result, modifierErrors);
    }

    public override string Name => _mergedDeclaration.Name;

    public override Symbol ContainingSymbol => ContainingMemberContainer;

    public override MemberContainerSymbol ContainingMemberContainer { get; }

    public override NamedTypeKind Kind => GetTypeKind(_mergedDeclaration);
    public override SpecialType SpecialType { get; }

    private static NamedTypeKind GetTypeKind(MergedTypeDeclaration declaration)
    {
        return declaration.Kind switch
        {
            DeclarationKind.Namespace => throw new InvalidOperationException("Type kind cannot be a namespace"),
            DeclarationKind.Attribute => NamedTypeKind.Attribute,
            DeclarationKind.Class => NamedTypeKind.Class,
            DeclarationKind.Concept => NamedTypeKind.Concept,
            DeclarationKind.Enum => NamedTypeKind.Enum,
            _ => throw new InvalidOperationException("Invalid declaration kind"),
        };
    }

    public override ImmutableArray<Location> Locations
    {
        get
        {
            if (!field.IsDefault)
                return field;

            ImmutableInterlocked.InterlockedCompareExchange(
                ref field,
                [.. _mergedDeclaration.Declarations.Select(d => d.Location)],
                default
            );
            return field;
        }
    }

    public override ImmutableArray<SyntaxReference> DeclaringSyntaxReferences
    {
        get
        {
            if (!field.IsDefault)
                return field;

            ImmutableInterlocked.InterlockedCompareExchange(
                ref field,
                [.. _mergedDeclaration.Declarations.Select(d => d.SyntaxReference)],
                default
            );
            return field;
        }
    }
    public override DeclaredVisibility DeclaredVisibility => DeclaredVisibility.FromDeclarationModifiers(_modifiers);

    public override bool IsFileLocal => _modifiers.HasFlag(DeclarationModifiers.File);

    internal override bool IsPartial => _modifiers.HasFlag(DeclarationModifiers.Partial);

    public override SpecialOperationKind DestructorKind
    {
        get { return _destructorKind.GetOrInitialize(this, static @this => @this.ComputeDestructorKind()); }
    }

    public override ImmutableArray<TypeSymbol> AllConcepts
    {
        get { return LazyComputation.LazyCompute(ref field, this, static t => t.ComputeAllConcepts()); }
    }

    private ImmutableArray<TypeSymbol> ComputeAllConcepts()
    {
        var explored = new HashSet<TypeSymbol>();
        var toExplore = new Queue<TypeSymbol>();
        foreach (var concept in Concepts)
        {
            toExplore.Enqueue(concept);
        }

        var builder = ImmutableArray.CreateBuilder<TypeSymbol>();
        while (toExplore.TryDequeue(out var concept))
        {
            builder.Add(concept);

            var unwrappedConcept = (NamedTypeSymbol)concept.UnwrapTypeAlias();

            foreach (var superType in unwrappedConcept.Concepts.Where(explored.Add))
            {
                toExplore.Enqueue(superType);
            }
        }

        return builder.DrainToImmutable();
    }

    public override ImmutableArray<TypeSymbol> Concepts => GetDeclaredBases().Concepts;

    public override bool IsGeneric =>
        _mergedDeclaration.Declarations[0].SyntaxReference.Syntax
            is IGenericSyntaxDeclaration { GenericParameters: not null };
    public override bool IsConcrete => !IsGeneric;
    public override int Arity =>
        _mergedDeclaration.Declarations[0].SyntaxReference.Syntax
            is IGenericSyntaxDeclaration { GenericParameters.Parameters.Count: var count }
            ? count
            : 0;

    public override ImmutableArray<GenericParameterSymbol> GenericParameters
    {
        get
        {
            return LazySymbols.LazyCompute(
                ref field,
                this,
                static (@this, context) => @this.ComputeGenericParameters(context),
                static (@this, context) =>
                {
                    @this.AddDeclarationDiagnostics(context);
                }
            );
        }
    }

    private ImmutableArray<GenericParameterSymbol> ComputeGenericParameters(BindingContext context)
    {
        if (
            _mergedDeclaration.Declarations[0].SyntaxReference.Syntax
            is not IGenericSyntaxDeclaration { GenericParameters.Parameters: var parameters }
        )
        {
            return [];
        }

        var constraintsSource = _mergedDeclaration
            .Declarations.Select(d => d.SyntaxReference.Syntax)
            .OfType<IGenericSyntaxDeclaration>()
            .Select(d => d.Constraints)
            .FirstOrDefault(d => d is not null);

        return this.ComputeGenericParameterSymbols(parameters, constraintsSource?.Constraints ?? [], context);
    }

    public override ImmutableArray<GenericArgument> GenericArguments
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this =>
            {
                return [.. @this.GenericParameters.Select(p => (GenericArgument)p)];
            }); }
    }

    public override ImmutableArray<NamedTypeSymbol> NestedTypes
    {
        get
        {
            return LazySymbols.LazyCompute(
                ref field,
                this,
                static (@this, context) => @this.ComputeNestedTypes(context),
                static (@this, context) =>
                {
                    @this.AddDeclarationDiagnostics(context);
                }
            );
        }
    }

    private ImmutableArray<NamedTypeSymbol> ComputeNestedTypes(BindingContext context)
    {
        return [.. _mergedDeclaration.Members.Select(m => BuildSymbol(m, context))];
    }

    public override ImmutableArray<TypeAliasSymbol> TypeAliases
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this => @this.ComputeTypeAliases()); }
    }

    private ImmutableArray<TypeAliasSymbol> ComputeTypeAliases()
    {
        ImmutableArray<TypeAliasSymbol>.Builder? builder = null;
        var declaredAliases = GetDeclaredMembers().TypeAliases;

        if (Kind != NamedTypeKind.Enum)
            return builder?.DrainToImmutable() ?? declaredAliases;

        builder ??= declaredAliases.ToBuilder();
        builder.Add(new SynthesizedEnumUnderlyingType(DeclaringCompilation, this));

        return builder.DrainToImmutable();
    }

    public override ImmutableArray<VariableSymbol> Fields
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this => @this.ComputeFields()); }
    }

    private ImmutableArray<VariableSymbol> ComputeFields()
    {
        var declaredMembers = GetDeclaredMembers();
        var declaredFields = declaredMembers.Fields;

        ImmutableArray<VariableSymbol>.Builder? builder = null;
        foreach (
            var backingField in declaredMembers
                .Properties.Select(property => property.BackingField)
                .OfType<VariableSymbol>()
        )
        {
            builder ??= declaredFields.ToBuilder();
            builder.Add(backingField);
        }

        // Variable declarations should be sorted by position so we get stable layouts.
        builder?.Sort((a, b) => a.GetLexicalSortKey().CompareTo(b.GetLexicalSortKey()));
        return builder?.DrainToImmutable() ?? declaredFields;
    }

    public override ImmutableArray<FunctionSymbol> Methods
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this => @this.ComputeMethods()); }
    }

    private ImmutableArray<FunctionSymbol> ComputeMethods()
    {
        ImmutableArray<FunctionSymbol>.Builder? builder = null;
        var declaredMembers = GetDeclaredMembers();
        var declaredMethods = declaredMembers.Methods;

        foreach (var property in declaredMembers.Properties)
        {
            var getters = property.GetMethods;
            if (!getters.IsEmpty)
            {
                builder ??= declaredMethods.ToBuilder();
                builder.AddRange(getters);
            }

            var setter = property.SetMethod;
            if (setter is null)
                continue;
            builder ??= declaredMethods.ToBuilder();
            builder.Add(setter);
        }

        if (Kind == NamedTypeKind.Class && SpecialType == SpecialType.None)
        {
            if (!declaredMethods.Any(x => x.Name == CommonNames.Ctor))
            {
                builder ??= declaredMethods.ToBuilder();
                builder.Add(new SynthesizedDefaultConstructor(DeclaringCompilation, this));
            }

            if (!declaredMethods.Any(x => x.Name == CommonNames.Dtor))
            {
                builder ??= declaredMethods.ToBuilder();
                builder.Add(new SynthesizedDefaultDestructor(DeclaringCompilation, this));
            }
        }

        return builder?.DrainToImmutable() ?? declaredMethods;
    }

    public override ImmutableArray<PropertySymbol> Properties
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this => @this.ComputeProperties()); }
    }

    private ImmutableArray<PropertySymbol> ComputeProperties()
    {
        return GetDeclaredMembers().Properties;
    }

    public override ImmutableArray<EnumOrdinalSymbol> EnumOrdinals
    {
        get
        {
            return LazySymbols.LazyCompute(
                ref field,
                this,
                static (@this, context) => @this.ComputeEnumOrdinals(context),
                static (@this, context) => @this.AddDeclarationDiagnostics(context)
            );
        }
    }

    private ImmutableArray<EnumOrdinalSymbol> ComputeEnumOrdinals(BindingContext context)
    {
        if (Kind != NamedTypeKind.Enum)
            return [];

        SourceEnumOrdinalSymbol? current = null;

        using var declarationList = _mergedDeclaration
            .Declarations.AsValueEnumerable()
            .Select(d => (EnumDeclarationSyntax)d.SyntaxReference.Syntax)
            .Where(d => d.Ordinals.Count > 0)
            .ToArrayPool();

        if (declarationList.Size == 0)
            return [];

        var requireExplicitFirstElement = declarationList.Size > 1;

        var builder = ImmutableArray.CreateBuilder<EnumOrdinalSymbol>();
        var reportedOrdinalError = false;
        foreach (var declaration in declarationList.Span)
        {
            if (!reportedOrdinalError && requireExplicitFirstElement && declaration.Ordinals[0].Value is null)
            {
                context.Diagnostics?.Add(Diagnostic.PartialEnumOrdinalMustBeExplicit(declaration.Ordinals[0].Location));
                reportedOrdinalError = true;
            }

            foreach (var (i, ordinal) in declaration.Ordinals.AsValueEnumerable().Index())
            {
                current = new SourceEnumOrdinalSymbol(DeclaringCompilation, ordinal, this, i, current);
                builder.Add(current);
            }
        }

        return builder.DrainToImmutable();
    }

    public override ImmutableArray<ParameterSymbol> AttributeParameters
    {
        get
        {
            return LazySymbols.LazyCompute(
                ref field,
                this,
                static (@this, context) => @this.ComputeAttributeParameters(context),
                static (@this, context) => @this.AddDeclarationDiagnostics(context)
            );
        }
    }

    private ImmutableArray<ParameterSymbol> ComputeAttributeParameters(BindingContext context)
    {
        if (Kind != NamedTypeKind.Attribute)
            return [];

        var declarations = _mergedDeclaration.Declarations;
        Debug.Assert(declarations.Length == 1);
        var syntax = (AttributeDeclarationSyntax)declarations[0].SyntaxReference.Syntax;

        if (syntax.Parameters is null || syntax.Parameters.Parameters.Count == 0)
        {
            return [];
        }

        var seenDefaultValue = false;
        var builder = ImmutableArray.CreateBuilder<ParameterSymbol>();
        foreach (var (i, parameter) in syntax.Parameters.Parameters.AsValueEnumerable().Index())
        {
            var name = parameter.Name.IdentifierName;

            var symbol = new SourceAttributeParameterSymbol(DeclaringCompilation, this, parameter, i);
            builder.Add(symbol);

            if (symbol.HasDefaultValue)
            {
                seenDefaultValue = true;
            }
            else if (seenDefaultValue)
            {
                context.Diagnostics?.Add(Diagnostic.DefaultValueAfterNonDefaultValue(parameter.Location, name));
            }
        }

        return builder.DrainToImmutable();
    }

    private DeclaredMembers GetDeclaredMembers()
    {
        return LazySymbols.LazyCompute(
            ref _declaredMembers,
            this,
            static (@this, context) => @this.CreateDeclaredMembers(context),
            static (@this, context) => @this.AddDeclarationDiagnostics(context)
        );
    }

    private DeclaredMembers CreateDeclaredMembers(BindingContext context)
    {
        var fields = ImmutableArray.CreateBuilder<VariableSymbol>();
        var methods = ImmutableArray.CreateBuilder<FunctionSymbol>();
        var properties = ImmutableArray.CreateBuilder<PropertySymbol>();
        var typeAliases = ImmutableArray.CreateBuilder<TypeAliasSymbol>();
        foreach (
            var syntax in _mergedDeclaration
                .Declarations.AsValueEnumerable()
                .SelectMany(x => GetSyntaxMembers(x).AsValueEnumerable())
        )
        {
            switch (syntax)
            {
                case FieldDeclarationSyntax field:
                    fields.Add(BuildSymbol(field, context));
                    break;
                case FunctionDeclarationSyntax function:
                    methods.Add(BuildSymbol(function, context));
                    break;
                case ConstructorDeclarationSyntax constructor:
                    methods.Add(BuildSymbol(constructor, context));
                    break;
                case DestructorDeclarationSyntax destructor:
                    methods.Add(BuildSymbol(destructor, context));
                    break;
                case PropertyDeclarationSyntax property:
                {
                    var symbol = BuildSymbol(property, context);
                    properties.Add(symbol);
                    break;
                }
                case TypeAliasDeclarationSyntax typeAliasDeclaration:
                    typeAliases.Add(BuildSymbol(typeAliasDeclaration, context));
                    break;
            }
        }

        return new DeclaredMembers
        {
            Fields = fields.DrainToImmutable(),
            Methods = methods.DrainToImmutable(),
            Properties = properties.DrainToImmutable(),
            TypeAliases = typeAliases.DrainToImmutable(),
        };
    }

    private DeclaredBases GetDeclaredBases()
    {
        return LazySymbols.LazyCompute(
            ref _declaredBases,
            this,
            static (@this, context) => @this.CreateDeclaredBases(context),
            static (@this, context) => @this.AddDeclarationDiagnostics(context)
        );
    }

    private DeclaredBases CreateDeclaredBases(BindingContext context)
    {
        if (Kind == NamedTypeKind.Attribute)
            return DeclaredBases.Empty;

        TypeSymbol? baseType = null;
        var seenConcepts = new HashSet<TypeSymbol>();
        var concepts = ImmutableArray.CreateBuilder<TypeSymbol>();
        var reportedBaseTypeMismatch = false;
        Location? baseTypeLocation = null;

        foreach (
            var syntax in _mergedDeclaration
                .Declarations.AsValueEnumerable()
                .Select(declaration => (TypeDeclarationSyntax)declaration.SyntaxReference.Syntax)
        )
        {
            if (syntax.BaseList is null)
                continue;

            var semanticModel = DeclaringCompilation.GetSemanticModel(syntax.SyntaxTree);
            var binder = semanticModel.GetBinder(syntax);
            foreach (var (i, typeSyntax) in syntax.BaseList.Types.AsValueEnumerable().Index())
            {
                var type = binder.ResolveType(typeSyntax, context);
                if (type.IsErrorType)
                    continue;

                var unwrappedType = type.UnwrapTypeAlias();
                if (unwrappedType is not NamedTypeSymbol namedType)
                {
                    context.Diagnostics?.Add(Diagnostic.InvalidBaseType(typeSyntax.Location, type));
                    continue;
                }

                switch (namedType.Kind)
                {
                    case NamedTypeKind.Class:
                        if (i != 0)
                        {
                            context.Diagnostics?.Add(Diagnostic.InvalidBaseClassPlacement(typeSyntax.Location, type));
                        }

                        // Enum underlying types are handled elsewhere
                        if (Kind == NamedTypeKind.Enum)
                            break;

                        if (baseType is null)
                        {
                            baseType = namedType;
                            baseTypeLocation = typeSyntax.Location;
                        }
                        else if (!reportedBaseTypeMismatch)
                        {
                            reportedBaseTypeMismatch = true;
                            Debug.Assert(baseTypeLocation is not null);
                            context.Diagnostics?.Add(
                                Diagnostic.BaseTypeMismatch(typeSyntax.Location, [baseTypeLocation], this)
                            );
                        }
                        break;
                    case NamedTypeKind.Interface:
                        // TODO: Not implemented yet
                        break;
                    case NamedTypeKind.Concept:
                        if (seenConcepts.Add(namedType))
                        {
                            concepts.Add(namedType);
                        }
                        break;
                    case NamedTypeKind.Enum:
                    case NamedTypeKind.Variant:
                    case NamedTypeKind.Attribute:
                        context.Diagnostics?.Add(Diagnostic.InvalidBaseType(typeSyntax.Location, unwrappedType));
                        continue;
                    default:
                        throw new InvalidOperationException("Invalid named type kind");
                }
            }
        }

        return new DeclaredBases { Base = baseType, Concepts = concepts.DrainToImmutable() };
    }

    public override ImmutableArray<Symbol> GetMembers()
    {
        if (!_members.IsDefault)
            return _members;

        ImmutableInterlocked.InterlockedCompareExchange(ref _members, ComputeMembers(), default);
        return _members;
    }

    public override ImmutableArray<Symbol> GetMembers(string name)
    {
        return GetNameToMembersMap().GetValueOrDefault(name, []);
    }

    public override ImmutableArray<Symbol> GetMembers(ReadOnlySpan<char> name)
    {
        return GetNameToMembersMap().GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(name, out var value)
            ? value
            : [];
    }

    public override ImmutableArray<TSymbol> GetMembers<TSymbol>()
    {
        return _memberCache.GetMembers<TSymbol>();
    }

    public override ImmutableArray<TSymbol> GetMembers<TSymbol>(ReadOnlySpan<char> name)
    {
        return _memberCache.GetMembersByName<TSymbol>(name);
    }

    private ImmutableArray<Symbol> ComputeMembers()
    {
        var members = GetNameToMembersMap().Values.AsValueEnumerable().SelectMany(v => v.AsValueEnumerable()).ToArray();
        Array.Sort(members, SymbolLocationComparer.Get(DeclaringCompilation));
        return ImmutableCollectionsMarshal.AsImmutableArray(members);
    }

    private FrozenDictionary<string, ImmutableArray<Symbol>> GetNameToMembersMap()
    {
        if (_nameToMembersMap is not null)
            return _nameToMembersMap;

        using var context = BindingContext.Create();
        if (Interlocked.CompareExchange(ref _nameToMembersMap, MakeNameToMembersMap(), null) is not null)
            return _nameToMembersMap;

        AddDeclarationDiagnostics(context);
        _completionState.MarkPartComplete(CompletionPart.Members);
        return _nameToMembersMap;
    }

    private FrozenDictionary<string, ImmutableArray<Symbol>> MakeNameToMembersMap()
    {
        var builder = new Dictionary<string, ImmutableArray<Symbol>.Builder>();

        foreach (var symbol in NestedTypes)
        {
            builder.GetOrAdd(symbol.Name, ImmutableArray.CreateBuilder<Symbol>).Add(symbol);
        }

        foreach (var alias in TypeAliases)
        {
            builder.GetOrAdd(alias.Name, ImmutableArray.CreateBuilder<Symbol>).Add(alias);
        }

        foreach (var field in Fields)
        {
            builder.GetOrAdd(field.Name, ImmutableArray.CreateBuilder<Symbol>).Add(field);
        }

        foreach (var field in Methods)
        {
            builder.GetOrAdd(field.Name, ImmutableArray.CreateBuilder<Symbol>).Add(field);
        }

        foreach (var property in Properties)
        {
            builder.GetOrAdd(property.Name, ImmutableArray.CreateBuilder<Symbol>).Add(property);
        }

        foreach (var ordinal in EnumOrdinals)
        {
            builder.GetOrAdd(ordinal.Name, ImmutableArray.CreateBuilder<Symbol>).Add(ordinal);
        }

        foreach (var parameter in AttributeParameters)
        {
            builder.GetOrAdd(parameter.Name, ImmutableArray.CreateBuilder<Symbol>).Add(parameter);
        }

        return builder.ToFrozenDictionary(pair => pair.Key, pair => pair.Value.DrainToImmutable());
    }

    private static SyntaxList<DeclarationSyntax> GetSyntaxMembers(SingleTypeDeclaration x)
    {
        return x.SyntaxReference.Syntax switch
        {
            ClassDeclarationSyntax cu => cu.Members,
            ConceptDeclarationSyntax concept => concept.Members,
            EnumDeclarationSyntax @enum => @enum.Members,
            _ => new SyntaxList<DeclarationSyntax>(),
        };
    }

    private NamedTypeSymbol BuildSymbol(MergedTypeDeclaration declaration, BindingContext context)
    {
        return new SourceNamedTypeSymbol(DeclaringCompilation, declaration, this, context);
    }

    private TypeAliasSymbol BuildSymbol(TypeAliasDeclarationSyntax typeAliasDeclaration, BindingContext context)
    {
        var location = typeAliasDeclaration.Identifier.Location;
        return new SourceTypeAliasSymbol(DeclaringCompilation, this, typeAliasDeclaration, location, context);
    }

    private VariableSymbol BuildSymbol(FieldDeclarationSyntax fieldDeclaration, BindingContext context)
    {
        return new SourceFieldSymbol(DeclaringCompilation, this, fieldDeclaration, context);
    }

    private FunctionSymbol BuildSymbol(FunctionDeclarationSyntax functionDeclaration, BindingContext context)
    {
        var location = functionDeclaration.Identifier.Location;
        return new SourceFunctionSymbol(
            DeclaringCompilation,
            this,
            FunctionKind.Ordinary,
            location,
            functionDeclaration,
            context
        );
    }

    private FunctionSymbol BuildSymbol(ConstructorDeclarationSyntax constructorDeclaration, BindingContext context)
    {
        return new SourceConstructorSymbol(DeclaringCompilation, this, constructorDeclaration, context);
    }

    private FunctionSymbol BuildSymbol(DestructorDeclarationSyntax constructorDeclaration, BindingContext context)
    {
        return new SourceDestructorSymbol(DeclaringCompilation, this, constructorDeclaration, context);
    }

    private PropertySymbol BuildSymbol(PropertyDeclarationSyntax propertyDeclaration, BindingContext context)
    {
        var location = propertyDeclaration.Identifier.Location;
        return new SourcePropertySymbol(DeclaringCompilation, this, propertyDeclaration, location, context);
    }

    private void LazyMemberChecks()
    {
        if (_completionState.IsComplete(CompletionPart.FinishChecks))
            return;

        if (!_completionState.MarkPartComplete(CompletionPart.StartChecks))
            return;

        using var context = BindingContext.Create();
        try
        {
            foreach (var (name, members) in GetNameToMembersMap())
            {
                SourceMemberContainerSymbol.ValidateMembers(name, members, context);
            }

            switch (Kind)
            {
                case NamedTypeKind.Class:
                    // Ensure that the concepts and their diagnostics are resolved
                    _ = GetConceptImplementations();
                    break;
                case NamedTypeKind.Interface:
                    break;
                case NamedTypeKind.Concept:
                    break;
                case NamedTypeKind.Enum:
                    EnumSpecificMemberChecks(context);
                    break;
                case NamedTypeKind.Variant:
                case NamedTypeKind.Attribute:
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }

            AddDeclarationDiagnostics(context);
        }
        finally
        {
            _completionState.MarkPartComplete(CompletionPart.FinishChecks);
        }
    }

    private void ValidateEnumOrdinals(BindingContext context)
    {
        if (Kind != NamedTypeKind.Enum)
            return;

        var ordinals = EnumOrdinals;
        if (ordinals.IsEmpty)
            return;

        var seenValues = new HashSet<ConstantValue>();

        foreach (var ordinal in ordinals)
        {
            if (seenValues.Add(ordinal.Value))
                continue;

            var syntax = (EnumOrdinalDeclarationSyntax)ordinal.DeclaringSyntaxReferences.Single().Syntax;
            var location = syntax.Value?.Location ?? syntax.Location;
            context.Diagnostics?.Add(Diagnostic.EnumOrdinalNotUnique(location, ordinal.Value));
        }
    }

    private void EnumSpecificMemberChecks(BindingContext context)
    {
        ValidateEnumOrdinals(context);

        foreach (var field in Fields.AsValueEnumerable().Where(field => field.IsInstance))
        {
            context.Diagnostics?.Add(Diagnostic.EnumFieldMustBeStatic(field.FirstLocation()));
        }

        foreach (var ctor in Methods.AsValueEnumerable().Where(m => m.Kind == FunctionKind.Constructor))
        {
            context.Diagnostics?.Add(Diagnostic.CannotHaveConstructors(ctor.FirstLocation(), "Enums"));
        }
    }

    public override TypeSymbol? EnumUnderlyingType
    {
        get
        {
            if (Kind != NamedTypeKind.Enum)
                return null;

            if (field is not null)
                return field;

            using var context = BindingContext.Create();
            if (Interlocked.CompareExchange(ref field, ComputeUnderlyingType(context), null) is not null)
                return field;

            AddDeclarationDiagnostics(context);
            _completionState.MarkPartComplete(CompletionPart.EnumUnderlyingType);
            return field;
        }
    }

    private NamedTypeSymbol ComputeUnderlyingType(BindingContext context)
    {
        // Fallback is i32 to line up with what C, C++, and C# use for defaults
        const SpecialType defaultUnderlyingType = SpecialType.I32;

        // TODO: Currently we don't actually have a syntax for the underlying type, once we do, we need to parse that
        NamedTypeSymbol? underlyingType = null;
        Location? primaryLocation = null;
        List<Location>? secondaryLocations = null;
        foreach (
            var syntax in _mergedDeclaration
                .Declarations.AsValueEnumerable()
                .Select(declaration => (EnumDeclarationSyntax)declaration.SyntaxReference.Syntax)
        )
        {
            if (syntax.BaseList is null)
                continue;

            var factory = DeclaringCompilation.GetBinderFactory(syntax.SyntaxTree);
            var binder = factory.GetBinder(syntax);
            var baseType = syntax.BaseList.Types[0];
            primaryLocation ??= baseType.Location;

            var resolvedType = (NamedTypeSymbol)binder.ResolveType(baseType, context);
            // If the first type is an interface or a concept then we don't care about it because that's not the
            // underlying type of an enum.
            //
            // Note: enums are not allow to implement interfaces, but that is a different story.
            if (resolvedType.Kind is NamedTypeKind.Interface or NamedTypeKind.Concept)
                continue;
            if (underlyingType is null)
            {
                underlyingType = resolvedType;
            }
            else
            {
                secondaryLocations ??= [];
                secondaryLocations.Add(baseType.Location);
            }
        }

        if (underlyingType is null)
            return DeclaringCompilation.GetSpecialType(defaultUnderlyingType);

        Debug.Assert(primaryLocation is not null);
        if (secondaryLocations is not null)
        {
            context.Diagnostics?.Add(Diagnostic.BaseTypeMismatch(primaryLocation, secondaryLocations, this));
        }

        if (
            underlyingType.SpecialType.IsInteger
            && underlyingType.SpecialType is not SpecialType.I128 and not SpecialType.U128
        )
        {
            return underlyingType;
        }

        context.Diagnostics?.Add(Diagnostic.InvalidEnumBaseType(primaryLocation, this));
        return DeclaringCompilation.GetSpecialType(defaultUnderlyingType);
    }

    public override TypeSizeKind SizeKind
    {
        get { return _sizeKind.GetOrInitialize(this, p => p.ComputeSizeKind()); }
    }

    public override bool IsDefaultConstructible
    {
        get
        {
            if (_isDefaultConstructible.HasValue)
                return _isDefaultConstructible.Value;

            var isDefaultConstructible = this.ComputeIsDefaultConstructible();
            Interlocked.Exchange(ref _isDefaultConstructible, isDefaultConstructible.ToThreeState());
            return isDefaultConstructible;
        }
    }

    internal override WellKnownAttribute WellKnownAttribute =>
        _attributeType.GetOrInitialize(this, WellKnownAttributeDataBuilder.GetWellKnownAttributeKind);

    public override ImmutableArray<AttributeData> GetAttributes()
    {
        if (!_attributes.IsDefault)
            return _attributes;

        using var context = BindingContext.Create();
        if (!ImmutableInterlocked.InterlockedInitialize(ref _attributes, ComputeAttributes(context)))
            return _attributes;

        AddDeclarationDiagnostics(context);
        _completionState.MarkPartComplete(CompletionPart.Attributes);
        return _attributes;
    }

    private ImmutableArray<AttributeData> ComputeAttributes(BindingContext context)
    {
        var compilation = DeclaringCompilation;
        Debug.Assert(compilation is not null);
        return _mergedDeclaration
            .Declarations.AsValueEnumerable()
            .SelectMany(x =>
            {
                var semanticModel = compilation.GetSemanticModel(x.SyntaxReference.SyntaxTree);
                var typeSyntax = (BaseTypeDeclarationSyntax)x.SyntaxReference.Syntax;
                var binder = semanticModel.GetBinder(typeSyntax);
                return binder.BindAttributes(typeSyntax.Attributes, context).AsValueEnumerable();
            })
            .ToImmutableArray();
    }

    private protected override bool IsCompletable => true;

    internal override bool IsComplete(CompletionPart part)
    {
        return _completionState.IsComplete(part);
    }

    internal override void ForceComplete(
        SourceLocation? location,
        Predicate<Symbol>? filter,
        CancellationToken cancellationToken
    )
    {
        if (filter?.Invoke(this) == false)
            return;

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var incompletePart = _completionState.NextIncompletePart;
            switch (incompletePart)
            {
                case CompletionPart.Attributes:
                    _ = GetAttributes();
                    break;
                case CompletionPart.BaseTypeStarted:
                case CompletionPart.BaseTypeCompleted:
                    if (_completionState.MarkPartComplete(CompletionPart.BaseTypeStarted))
                    {
                        using var context = BindingContext.Create();
                        CheckBaseType(context);
                        AddDeclarationDiagnostics(context);
                        _completionState.MarkPartComplete(CompletionPart.BaseTypeCompleted);
                    }
                    break;
                case CompletionPart.InterfacesStarted:
                case CompletionPart.InterfacesCompleted:
                    if (_completionState.MarkPartComplete(CompletionPart.InterfacesStarted))
                    {
                        using var context = BindingContext.Create();
                        CheckInterfaces(context);
                        AddDeclarationDiagnostics(context);
                        _completionState.MarkPartComplete(CompletionPart.InterfacesCompleted);
                    }
                    break;
                case CompletionPart.EnumUnderlyingType:
                    _ = EnumUnderlyingType;
                    _completionState.MarkPartComplete(CompletionPart.EnumUnderlyingType);
                    break;
                case CompletionPart.Members:
                    _ = GetNameToMembersMap();
                    break;
                case CompletionPart.MembersCompleted:
                {
                    var allCompleted = true;

                    foreach (var member in GetMembers())
                    {
                        ForceCompleteMemberConditionally(location, filter, member, cancellationToken);
                        allCompleted &= member.IsComplete(CompletionPart.Members);
                    }

                    if (allCompleted)
                    {
                        _completionState.MarkPartComplete(CompletionPart.MembersCompleted);
                        break;
                    }
                    var allParts =
                        location is null && filter is null
                            ? CompletionPart.TypeAll
                            : CompletionPart.TypeAll & ~CompletionPart.MembersCompleted;
                    _completionState.MarkPartComplete(allParts);
                    return;
                }
                case CompletionPart.StartChecks or CompletionPart.FinishChecks:
                    LazyMemberChecks();
                    break;
                case CompletionPart.None:
                    return;
                default:
                    // Any other values are for other kinds of symbols
                    _completionState.MarkPartComplete(CompletionPart.All & ~CompletionPart.TypeAll);
                    break;
            }

            _completionState.WaitPartComplete(incompletePart, cancellationToken);
        }
    }

    private void CheckBaseType(BindingContext context)
    {
        // TODO: For now we don't have base types
    }

    private void CheckInterfaces(BindingContext context)
    {
        // TODO: For now we don't have any checks to perform because most of those have to do with generics
        _ = Concepts;
    }

    internal override ConceptImplementations GetConceptImplementations()
    {
        return LazySymbols.LazyCompute(
            ref _conceptImplementations,
            this,
            static (t, context) => t.ComputeConceptImplementations(context),
            static (t, context) => t.AddDeclarationDiagnostics(context)
        );
    }

    private ConceptImplementations ComputeConceptImplementations(BindingContext context)
    {
        // If we are a concept, we don't have any implementations
        if (Kind == NamedTypeKind.Concept)
            return ConceptImplementations.Empty;

        var requirementIndex = GetRequirementIndex();

        var mappedMethods = new Dictionary<FunctionSymbol, FunctionSymbol>();
        var mappedProperties = new Dictionary<PropertySymbol, PropertySymbol>();

        var missingMembers = new Dictionary<NamedTypeSymbol, List<Symbol>>();

        foreach (var (name, methods) in requirementIndex.Methods)
        {
            var targetMethods = GetMembers<FunctionSymbol>(name);

            outer:
            foreach (var requirement in methods)
            {
                var concept = requirement.ContainingType.RequireNonNull();

                // ReSharper disable once ForeachCanBePartlyConvertedToQueryUsingAnotherGetEnumerator
                foreach (var candidate in targetMethods)
                {
                    if (
                        requirement.ReceiverQualifier != candidate.ReceiverQualifier
                        || requirement.Arity != candidate.Arity
                        || !requirement.ParameterTypes.SequenceEqual(candidate.ParameterTypes)
                    )
                        continue;
                    CheckMethod(requirement, candidate, concept);

                    continue outer;
                }

                var memberList = missingMembers.GetOrAdd(concept, () => []);
                memberList.Add(requirement);
            }
        }

        foreach (var (name, properties) in requirementIndex.Properties)
        {
            var targetProperties = GetMembers<PropertySymbol>(name);

            outer:
            foreach (var requirement in properties)
            {
                var concept = requirement.ContainingType.RequireNonNull();

                // ReSharper disable once ForeachCanBePartlyConvertedToQueryUsingAnotherGetEnumerator
                foreach (var candidate in targetProperties)
                {
                    if (
                        candidate.IsStatic != requirement.IsStatic
                        || candidate.IsIndexer != requirement.IsIndexer
                        || !candidate.ParameterTypes.SequenceEqual(requirement.ParameterTypes)
                    )
                        continue;
                    CheckProperty(requirement, candidate, concept);

                    continue outer;
                }

                var memberList = missingMembers.GetOrAdd(concept, () => []);
                memberList.Add(requirement);
            }
        }

        foreach (
            var (concept, member) in missingMembers.AsValueEnumerable().SelectMany(m => m.Value, (k, v) => (k.Key, v))
        )
        {
            context.Diagnostics?.Add(Diagnostic.MissingMember(Locations[0], Locations[1..], this, member, concept));
        }

        return new ConceptImplementations
        {
            Methods = mappedMethods.ToFrozenDictionary(),
            Properties = mappedProperties.ToFrozenDictionary(),
        };

        void CheckMethod(FunctionSymbol requirement, FunctionSymbol candidate, NamedTypeSymbol concept)
        {
            mappedMethods[requirement] = candidate;
            if (requirement.ReturnType != candidate.ReturnType)
            {
                context.Diagnostics?.Add(
                    Diagnostic.ReturnTypeMismatch(candidate.FirstLocation(), this, requirement, concept)
                );
            }

            if (candidate.DeclaredVisibility != DeclaredVisibility.Public)
            {
                context.Diagnostics?.Add(
                    Diagnostic.ImplicitImplementationsMustBePublic(
                        candidate.FirstLocation(),
                        this,
                        requirement,
                        concept
                    )
                );
            }
        }

        void CheckProperty(PropertySymbol requirement, PropertySymbol candidate, NamedTypeSymbol concept)
        {
            mappedProperties[requirement] = candidate;
            if (requirement.Type != candidate.Type)
            {
                context.Diagnostics?.Add(
                    Diagnostic.PropertyTypeMismatch(candidate.FirstLocation(), this, requirement, concept)
                );
            }

            var checkedAccessibility = false;
            if (candidate.DeclaredVisibility != DeclaredVisibility.Public)
            {
                context.Diagnostics?.Add(
                    Diagnostic.ImplicitImplementationsMustBePublic(
                        candidate.FirstLocation(),
                        this,
                        requirement,
                        concept
                    )
                );
                checkedAccessibility = true;
            }

            if (requirement.SetMethod is not null)
            {
                if (candidate.SetMethod is null)
                {
                    context.Diagnostics?.Add(
                        Diagnostic.MissingSetter(candidate.FirstLocation(), this, requirement, concept)
                    );
                }
                else if (!checkedAccessibility && candidate.SetMethod.DeclaredVisibility != DeclaredVisibility.Public)
                {
                    context.Diagnostics?.Add(
                        Diagnostic.ImplicitImplementationsAccessorsMustBePublic(
                            candidate.FirstLocation(),
                            this,
                            requirement,
                            "set",
                            concept
                        )
                    );
                }
            }

            foreach (var requiredGetter in requirement.GetMethods)
            {
                var match = candidate.GetMethods.FirstOrDefault(c => c.Kind == requiredGetter.Kind);
                if (match is null)
                {
                    context.Diagnostics?.Add(
                        Diagnostic.MissingGetter(
                            candidate.FirstLocation(),
                            this,
                            GetterName(requiredGetter.Kind),
                            requirement,
                            concept
                        )
                    );
                }
                else if (!checkedAccessibility && match.DeclaredVisibility != DeclaredVisibility.Public)
                {
                    context.Diagnostics?.Add(
                        Diagnostic.ImplicitImplementationsAccessorsMustBePublic(
                            candidate.FirstLocation(),
                            this,
                            requirement,
                            GetterName(match.Kind),
                            concept
                        )
                    );
                }
            }
        }
    }

    private static string GetterName(FunctionKind kind)
    {
        return kind switch
        {
            FunctionKind.PropertyGet => "get",
            FunctionKind.PropertyGetRef => " get ref",
            FunctionKind.PropertyGetMut => "get mut",
            FunctionKind.PropertyTake => "take",
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
        };
    }

    private readonly struct ConceptRequirementIndex
    {
        public required FrozenDictionary<string, ImmutableArray<FunctionSymbol>> Methods { get; init; }
        public required FrozenDictionary<string, ImmutableArray<PropertySymbol>> Properties { get; init; }
    }

    private ConceptRequirementIndex GetRequirementIndex()
    {
        var methods = new Dictionary<string, ImmutableArray<FunctionSymbol>.Builder>();
        var properties = new Dictionary<string, ImmutableArray<PropertySymbol>.Builder>();

        foreach (var concept in AllConcepts)
        {
            foreach (var method in concept.GetMembers<FunctionSymbol>())
            {
                // We want to skip property getters and setters, as we check on the satisfied property instead.
                if (
                    method.Kind
                    is FunctionKind.PropertyGet
                        or FunctionKind.PropertyGetMut
                        or FunctionKind.PropertyGetRef
                        or FunctionKind.PropertyTake
                        or FunctionKind.PropertySet
                )
                    continue;

                var builder = methods.GetOrAdd(method.Name, ImmutableArray.CreateBuilder<FunctionSymbol>);
                builder.Add(method);
            }

            foreach (var property in concept.GetMembers<PropertySymbol>())
            {
                var builder = properties.GetOrAdd(property.Name, ImmutableArray.CreateBuilder<PropertySymbol>);
                builder.Add(property);
            }
        }

        return new ConceptRequirementIndex
        {
            Methods = methods.ToFrozenDictionary(x => x.Key, x => x.Value.DrainToImmutable()),
            Properties = properties.ToFrozenDictionary(x => x.Key, x => x.Value.DrainToImmutable()),
        };
    }
}
