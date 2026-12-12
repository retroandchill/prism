// @file MetadataNamedTypeSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Diagnostics;
using Prism.Compiler.Semantic;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;
using Prism.Utils;
using ZLinq;
using TypeDefinition = Prism.Metadata.Symbols.TypeDefinition;

namespace Prism.Compiler.Symbols.Metadata;

internal sealed class MetadataNamedTypeSymbol
    : IMemberContainerSymbolData,
        ILocatableSymbolData,
        IVisibilityGuardedSymbolData,
        IAttributeHolderSymbolData,
        IWellKnownAttributeSymbolData
{
    private ImmutableArray<Symbol> _members;
    private ImmutableArray<AttributeData> _attributes;
    private ThreeState _isDefaultConstructible;
    private readonly TypeDefinition _definition;
    private readonly MetadataAssemblySymbol _containingAssembly;
    private PublicationOnlyValue<WellKnownAttribute> _attributeType;
    private readonly NamedTypeMemberCache _memberCache;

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

    public bool IsDynamicallySized => SpecialType == SpecialType.Str;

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

    private FrozenDictionary<string, ImmutableArray<NamedTypeSymbol>> NestedTypesByName
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this =>
            {
                return @this
                    .NestedTypes.AsValueEnumerable()
                    .GroupBy(t => t.Name)
                    .ToFrozenDictionary(g => g.Key, g => g.ToImmutableArray());
            }); }
    }

    private FrozenDictionary<string, ImmutableArray<TypeAliasSymbol>> TypeAliasesByName
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this =>
            {
                return @this
                    .TypeAliases.AsValueEnumerable()
                    .GroupBy(t => t.Name)
                    .ToFrozenDictionary(g => g.Key, g => g.ToImmutableArray());
            }); }
    }

    private FrozenDictionary<string, ImmutableArray<VariableSymbol>> FieldsByName
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this =>
            {
                return @this
                    .Fields.AsValueEnumerable()
                    .GroupBy(t => t.Name)
                    .ToFrozenDictionary(g => g.Key, g => g.ToImmutableArray());
            }); }
    }

    private FrozenDictionary<string, ImmutableArray<FunctionSymbol>> MethodsByName
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this =>
            {
                return @this
                    .Methods.AsValueEnumerable()
                    .GroupBy(t => t.Name)
                    .ToFrozenDictionary(g => g.Key, g => g.ToImmutableArray());
            }); }
    }

    private FrozenDictionary<string, ImmutableArray<EnumOrdinalSymbol>> EnumOrdinalsByName
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this =>
            {
                return @this
                    .EnumOrdinals.AsValueEnumerable()
                    .GroupBy(t => t.Name)
                    .ToFrozenDictionary(g => g.Key, g => g.ToImmutableArray());
            }); }
    }

    private FrozenDictionary<string, ImmutableArray<ParameterSymbol>> AttributeParametersByName
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this =>
            {
                return @this
                    .AttributeParameters.AsValueEnumerable()
                    .GroupBy(t => t.Name)
                    .ToFrozenDictionary(g => g.Key, g => g.ToImmutableArray());
            }); }
    }

    public ImmutableArray<NamedTypeSymbol> LookupNestedTypes(string name)
    {
        return NestedTypesByName.GetValueOrDefault(name, []);
    }

    public ImmutableArray<TypeAliasSymbol> LookupTypeAliases(string name)
    {
        return TypeAliasesByName.GetValueOrDefault(name, []);
    }

    public ImmutableArray<VariableSymbol> LookupFields(string name)
    {
        return FieldsByName.GetValueOrDefault(name, []);
    }

    public ImmutableArray<FunctionSymbol> LookupMethods(string name)
    {
        return MethodsByName.GetValueOrDefault(name, []);
    }

    public ImmutableArray<EnumOrdinalSymbol> LookupEnumOrdinals(string name)
    {
        return EnumOrdinalsByName.GetValueOrDefault(name, []);
    }

    public ImmutableArray<ParameterSymbol> LookupAttributeParameters(string name)
    {
        return AttributeParametersByName.GetValueOrDefault(name, []);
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
}
