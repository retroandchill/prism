// @file MetadataNamedTypeSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Diagnostics;
using Prism.Metadata.Symbols;
using Prism.Semantic;
using Prism.Utils;
using ZLinq;

namespace Prism.Symbols.Metadata;

internal sealed class MetadataNamedTypeSymbol : NamedTypeSymbol
{
    private ImmutableArray<Symbol> _members;
    private ImmutableArray<AttributeData> _attributes;
    private ThreeState _isDefaultConstructible;
    private readonly TypeDefinition _definition;
    private readonly MetadataAssemblySymbol _containingAssembly;
    private readonly NamedTypeMemberCache _memberCache;
    private ConceptImplementations? _conceptImplementations;
    private PublicationOnlyValue<WellKnownAttribute> _attributeType;
    private PublicationOnlyValue<TypeSizeKind> _sizeKind;
    private PublicationOnlyValue<SpecialOperationKind> _destructorKind;

    public MetadataNamedTypeSymbol(TypeDefinition definition, MetadataAssemblySymbol containingAssembly)
    {
        _definition = definition;
        _containingAssembly = containingAssembly;
        _memberCache = new NamedTypeMemberCache(this);
    }

    public override string Name => _definition.Name;
    public override Accessibility DeclaredAccessibility => _definition.Accessibility;
    public override bool IsFileLocal => _definition.IsFileLocal;
    public override NamedTypeKind Kind => _definition.Kind;

    public override SpecialType SpecialType => _definition.SpecialType;
    public override ImmutableArray<Location> Locations => _containingAssembly.Locations;

    public override Symbol ContainingSymbol => ContainingMemberContainer;

    public override MemberContainerSymbol ContainingMemberContainer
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

    public override AssemblySymbol ContainingAssembly => _containingAssembly;

    public override TypeSymbol? EnumUnderlyingType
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

    public override ImmutableArray<TypeSymbol> Concepts
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this =>
            {
                return @this
                    ._definition.Concepts.AsValueEnumerable()
                    .Select(x => @this._containingAssembly.GetReferencedType(x))
                    .ToImmutableArray();
            }); }
    }

    public override bool IsGeneric => Arity > 0;
    public override bool IsConcrete => !IsGeneric;
    public override int Arity => _definition.GenericParameters.Length;

    public override ImmutableArray<GenericParameterSymbol> GenericParameters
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

    public override ImmutableArray<GenericArgument> GenericArguments
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this =>
            {
                return [.. @this.GenericParameters.Select(p => (GenericArgument)p)];
            }); }
    }

    public override ImmutableArray<NamedTypeSymbol> NestedTypes
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this =>
            {
                return @this
                    ._definition.Types.AsValueEnumerable()
                    .Select(x => @this._containingAssembly.GetOrAddType(x))
                    .ToImmutableArray();
            }); }
    }

    public override ImmutableArray<TypeAliasSymbol> TypeAliases
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this =>
            {
                return @this
                    ._definition.TypeAliases.AsValueEnumerable()
                    .Select(x => @this._containingAssembly.GetOrAddTypeAlias(x))
                    .ToImmutableArray();
            }); }
    }

    public override ImmutableArray<VariableSymbol> Fields
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this =>
            {
                return @this
                    ._definition.Variables.AsValueEnumerable()
                    .Select(x => @this._containingAssembly.GetOrAddVariable(x))
                    .ToImmutableArray();
            }); }
    }

    public override ImmutableArray<FunctionSymbol> Methods
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this =>
            {
                return @this
                    ._definition.Functions.AsValueEnumerable()
                    .Select(x => @this._containingAssembly.GetOrAddFunction(x))
                    .ToImmutableArray();
            }); }
    }

    public override ImmutableArray<PropertySymbol> Properties
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this =>
            {
                return @this
                    ._definition.Properties.AsValueEnumerable()
                    .Select(x => @this._containingAssembly.GetOrAddProperty(x))
                    .ToImmutableArray();
            }); }
    }

    public override ImmutableArray<Symbol> GetMembers()
    {
        if (!_members.IsDefault)
            return _members;

        ImmutableInterlocked.InterlockedInitialize(ref _members, ComputeMembers());
        return _members;
    }

    public override ImmutableArray<Symbol> GetMembers(string name)
    {
        return MembersByName.GetValueOrDefault(name, []);
    }

    public override ImmutableArray<Symbol> GetMembers(ReadOnlySpan<char> name)
    {
        return MembersByName.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(name, out var value) ? value : [];
    }

    public override ImmutableArray<TSymbol> GetMembers<TSymbol>()
    {
        return _memberCache.GetMembers<TSymbol>();
    }

    public override ImmutableArray<TSymbol> GetMembers<TSymbol>(ReadOnlySpan<char> name)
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

    public override ImmutableArray<EnumOrdinalSymbol> EnumOrdinals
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

    public override ImmutableArray<ParameterSymbol> AttributeParameters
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

    internal override WellKnownAttribute WellKnownAttribute =>
        _attributeType.GetOrInitialize(this, WellKnownAttributeDataBuilder.GetWellKnownAttributeKind);

    public override ImmutableArray<AttributeData> GetAttributes()
    {
        if (!_attributes.IsDefault)
            return _attributes;

        ImmutableInterlocked.InterlockedInitialize(ref _attributes, _containingAssembly.GetAttributes(_definition));
        return _attributes;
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

    public override SpecialOperationKind DestructorKind
    {
        get { return _destructorKind.GetOrInitialize(this, p => p.ComputeDestructorKind()); }
    }

    internal override ConceptImplementations GetConceptImplementations()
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
