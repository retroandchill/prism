// @file MetadataNamedTypeSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Diagnostics;
using Prism.Compiler.Semantic;
using Prism.Metadata.Symbols;
using Prism.Semantic;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;
using Prism.Utils;
using ZLinq;

namespace Prism.Compiler.Symbols.Metadata;

internal sealed class MetadataNamedTypeSymbol
    : IMemberContainerSymbolData,
        ILocatableSymbolData,
        IVisibilityGuardedSymbolData,
        IAttributeHolderSymbolData,
        IWellKnownAttributeSymbolData,
        IConceptImplementingTypeSymbolData,
        IGenericSymbolData<NamedTypeSymbol>
{
    private ImmutableArray<Symbol> _members;
    private ImmutableArray<AttributeData> _attributes;
    private ThreeState _isDefaultConstructible;
    private readonly TypeDefinition _definition;
    private readonly MetadataAssemblySymbol _containingAssembly;
    private PublicationOnlyValue<WellKnownAttribute> _attributeType;
    private readonly NamedTypeMemberCache _memberCache;
    private ConceptImplementations? _conceptImplementations;
    private PublicationOnlyValue<TypeSizeKind> _sizeKind;
    private PublicationOnlyValue<SpecialOperationKind> _destructorKind;

    public MetadataNamedTypeSymbol(TypeDefinition definition, MetadataAssemblySymbol containingAssembly)
    {
        _definition = definition;
        _containingAssembly = containingAssembly;
        PublicSymbol = new NamedTypeSymbol(this);
        _memberCache = new NamedTypeMemberCache(PublicSymbol);
    }

    public NamedTypeSymbol PublicSymbol { get; }

    TypeSymbol ITypeSymbolData.PublicSymbol => PublicSymbol;
    Symbol ISymbolData.PublicSymbol => PublicSymbol;
    MemberContainerSymbol IMemberContainerSymbolData.PublicSymbol => PublicSymbol;

    public string Name => _definition.Name;
    public DeclaredVisibility DeclaredVisibility => _definition.Visibility;
    public bool IsFileLocal => _definition.IsFileLocal;
    public NamedTypeKind Kind => _definition.Kind;

    public SpecialType SpecialType => _definition.SpecialType;
    public ImmutableArray<Location> Locations => _containingAssembly.Locations;

    public Symbol ContainingSymbol => ContainingMemberContainer;

    public MemberContainerSymbol ContainingMemberContainer
    {
        get
        {
            if (field is not null)
                return field;

            Interlocked.CompareExchange(
                ref field,
                _containingAssembly.GetOrAddMemberContainer(_definition.Parent),
                null
            );
            return field;
        }
    }

    public AssemblySymbol ContainingAssembly => _containingAssembly.PublicSymbol;

    public TypeSymbol? EnumUnderlyingType
    {
        get
        {
            if (Kind != NamedTypeKind.Enum)
                return null;

            return LazyComputation.LazyCompute(ref field, this, static @this =>
            {
                var baseType = @this._definition.BaseType;
                Debug.Assert(baseType is not null);
                return @this._containingAssembly.GetReferencedType(baseType.Value);
            });
        }
    }

    public ImmutableArray<TypeSymbol> Concepts
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this =>
            {
                return @this
                    ._definition.Concepts.AsValueEnumerable()
                    .Select(x => @this._containingAssembly.GetReferencedType(x))
                    .ToImmutableArray();
            }); }
    }

    public bool IsGeneric => Arity > 0;
    public bool IsConcrete => !IsGeneric;
    public int Arity => _definition.GenericParameters.Length;

    public ImmutableArray<GenericParameterSymbol> GenericParameters
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this =>
            {
                return
                [
                    .. @this._definition.GenericParameters.Select(p =>
                        @this._containingAssembly.GetOrAddGenericParameter(p)
                    ),
                ];
            }); }
    }
    public ImmutableArray<GenericArgument> GenericArguments
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this =>
            {
                return [.. @this.GenericParameters.Select(p => (GenericArgument)p)];
            }); }
    }

    public NamedTypeSymbol Construct(params ImmutableArray<GenericArgument> arguments)
    {
        return SymbolConstruction.Construct(PublicSymbol, arguments);
    }

    public ImmutableArray<NamedTypeSymbol> NestedTypes
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this =>
            {
                return @this
                    ._definition.Types.AsValueEnumerable()
                    .Select(x => @this._containingAssembly.GetOrAddType(x))
                    .ToImmutableArray();
            }); }
    }

    public ImmutableArray<TypeAliasSymbol> TypeAliases
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this =>
            {
                return @this
                    ._definition.TypeAliases.AsValueEnumerable()
                    .Select(x => @this._containingAssembly.GetOrAddTypeAlias(x))
                    .ToImmutableArray();
            }); }
    }

    public ImmutableArray<VariableSymbol> Fields
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this =>
            {
                return @this
                    ._definition.Variables.AsValueEnumerable()
                    .Select(x => @this._containingAssembly.GetOrAddVariable(x))
                    .ToImmutableArray();
            }); }
    }

    public ImmutableArray<FunctionSymbol> Methods
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this =>
            {
                return @this
                    ._definition.Functions.AsValueEnumerable()
                    .Select(x => @this._containingAssembly.GetOrAddFunction(x))
                    .ToImmutableArray();
            }); }
    }

    public ImmutableArray<PropertySymbol> Properties
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this =>
            {
                return @this
                    ._definition.Properties.AsValueEnumerable()
                    .Select(x => @this._containingAssembly.GetOrAddProperty(x))
                    .ToImmutableArray();
            }); }
    }

    public ImmutableArray<Symbol> GetMembers()
    {
        if (!_members.IsDefault)
            return _members;

        ImmutableInterlocked.InterlockedInitialize(ref _members, ComputeMembers());
        return _members;
    }

    public ImmutableArray<Symbol> GetMembers(string name)
    {
        return MembersByName.GetValueOrDefault(name, []);
    }

    public ImmutableArray<Symbol> GetMembers(ReadOnlySpan<char> name)
    {
        return MembersByName.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(name, out var value) ? value : [];
    }

    public ImmutableArray<TSymbol> GetMembers<TSymbol>()
        where TSymbol : Symbol
    {
        return _memberCache.GetMembers<TSymbol>();
    }

    public ImmutableArray<TSymbol> GetMembers<TSymbol>(ReadOnlySpan<char> name)
        where TSymbol : Symbol
    {
        return _memberCache.GetMembersByName<TSymbol>(name);
    }

    private FrozenDictionary<string, ImmutableArray<Symbol>> MembersByName
    {
        get
        {
            if (field is not null)
                return field;

            Interlocked.CompareExchange(ref field, ComputeMembersByName(), null);
            return field;
        }
    }

    public ImmutableArray<EnumOrdinalSymbol> EnumOrdinals
    {
        get
        {
            return LazyComputation.LazyCompute(ref field, this, static @this =>
                @this
                    ._definition.EnumOrdinals.AsValueEnumerable()
                    .Select(x => @this._containingAssembly.GetOrAddEnumOrdinal(x))
                    .ToImmutableArray()
            );
        }
    }

    public ImmutableArray<ParameterSymbol> AttributeParameters
    {
        get
        {
            return LazyComputation.LazyCompute(ref field, this, static @this =>
                @this
                    ._definition.AttributeParameters.AsValueEnumerable()
                    .Select(x => @this._containingAssembly.GetOrAddParameter(x))
                    .ToImmutableArray()
            );
        }
    }

    public WellKnownAttribute WellKnownAttribute =>
        _attributeType.GetOrInitialize(PublicSymbol, WellKnownAttributeDataBuilder.GetWellKnownAttributeKind);

    private ImmutableArray<Symbol> ComputeMembers()
    {
        return ImmutableArray<Symbol>
            .CastUp(NestedTypes)
            .AsValueEnumerable()
            .Concat(ImmutableArray<Symbol>.CastUp(TypeAliases).AsValueEnumerable())
            .Concat(ImmutableArray<Symbol>.CastUp(Fields).AsValueEnumerable())
            .Concat(ImmutableArray<Symbol>.CastUp(Methods).AsValueEnumerable())
            .Concat(ImmutableArray<Symbol>.CastUp(Properties).AsValueEnumerable())
            .Concat(ImmutableArray<Symbol>.CastUp(EnumOrdinals).AsValueEnumerable())
            .Concat(ImmutableArray<Symbol>.CastUp(AttributeParameters).AsValueEnumerable())
            .ToImmutableArray();
    }

    private FrozenDictionary<string, ImmutableArray<Symbol>> ComputeMembersByName()
    {
        return GetMembers()
            .AsValueEnumerable()
            .GroupBy(x => x.Name)
            .ToFrozenDictionary(x => x.Key, x => x.ToImmutableArray());
    }

    public ImmutableArray<AttributeData> GetAttributes()
    {
        if (!_attributes.IsDefault)
            return _attributes;

        ImmutableInterlocked.InterlockedInitialize(ref _attributes, _containingAssembly.GetAttributes(_definition));
        return _attributes;
    }

    public TypeSizeKind SizeKind
    {
        get { return _sizeKind.GetOrInitialize(PublicSymbol, p => p.ComputeSizeKind()); }
    }

    public bool IsDefaultConstructible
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

    public SpecialOperationKind DestructorKind
    {
        get { return _destructorKind.GetOrInitialize(PublicSymbol, p => p.ComputeDestructorKind()); }
    }

    public ConceptImplementations GetConceptImplementations()
    {
        return LazyComputation.LazyCompute(ref _conceptImplementations, this, static @this =>
        {
            return new ConceptImplementations
            {
                Methods = @this._definition.MethodImplementations.ToFrozenDictionary(
                    x => @this._containingAssembly.GetReferencedFunction(x.Key),
                    x => @this._containingAssembly.GetOrAddFunction(x.Value)
                ),
                Properties = @this._definition.PropertyImplementations.ToFrozenDictionary(
                    x => @this._containingAssembly.GetReferencedProperty(x.Key),
                    x => @this._containingAssembly.GetOrAddProperty(x.Value)
                ),
            };
        });
    }
}
