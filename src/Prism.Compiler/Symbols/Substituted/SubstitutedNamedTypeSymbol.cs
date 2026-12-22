// @file SubstitutedNamedTypeSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using Prism.Compiler.Symbols.Wrapped;
using Prism.Semantic;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;
using Prism.Utils;
using ZLinq;

namespace Prism.Compiler.Symbols.Substituted;

internal abstract class SubstitutedNamedTypeSymbol : WrappedNamedTypeSymbol, IEquatableSymbolData
{
    private SubstitutionMap? _lazyMap;
    private readonly ISpecializationContext _specializationContext;
    private ImmutableArray<GenericParameterSymbol> _genericParameters;
    private ImmutableArray<Symbol> _members;
    private ImmutableDictionary<SymbolCompareKind, int> _cachedHashCodes = [];
    private readonly SubstitutionMap _inputMap;

    protected SubstitutedNamedTypeSymbol(
        MemberContainerSymbol newContainer,
        NamedTypeSymbol underlyingSymbol,
        SubstitutionMap map,
        NamedTypeSymbol? constructedFrom = null,
        ISpecializationContext? outerContext = null
    )
        : base(underlyingSymbol)
    {
        ContainingMemberContainer = newContainer;
        _inputMap = map;
        if (constructedFrom is not null)
        {
            ConstructedFrom = constructedFrom;
            Debug.Assert(ReferenceEquals(constructedFrom.ConstructedFrom, constructedFrom));
            _genericParameters = constructedFrom.GenericParameters;
            _lazyMap = map;
        }
        else
        {
            ConstructedFrom = PublicSymbol;
        }
        _specializationContext = new SpecializationContext(this, outerContext);
    }

    public SubstitutionMap SubstitutionMap
    {
        get
        {
            EnsureMapAndTypeParameters();
            return _lazyMap;
        }
    }

    public sealed override Symbol ContainingSymbol => ContainingMemberContainer;
    public sealed override MemberContainerSymbol ContainingMemberContainer { get; }

    protected sealed override NamedTypeSymbol GetOriginalDefinition() => UnderlyingSymbol;

    public sealed override NamedTypeSymbol ConstructedFrom { get; }

    public sealed override ImmutableArray<NamedTypeSymbol> NestedTypes
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this => @this.ComputeNestedTypes()); }
    }

    private ImmutableArray<NamedTypeSymbol> ComputeNestedTypes()
    {
        return [.. OriginalDefinition.NestedTypes.Select(x => x.Substitute(PublicSymbol, _specializationContext))];
    }

    public sealed override ImmutableArray<TypeAliasSymbol> TypeAliases
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this => @this.ComputeTypeAliases()); }
    }

    private ImmutableArray<TypeAliasSymbol> ComputeTypeAliases()
    {
        return [.. OriginalDefinition.TypeAliases.Select(x => x.Substitute(PublicSymbol, _specializationContext))];
    }

    public sealed override ImmutableArray<VariableSymbol> Fields
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this => @this.ComputeFields()); }
    }

    private ImmutableArray<VariableSymbol> ComputeFields()
    {
        return [.. OriginalDefinition.Fields.Select(x => x.Substitute(PublicSymbol, _specializationContext))];
    }

    public sealed override ImmutableArray<FunctionSymbol> Methods
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this => @this.ComputeMethods()); }
    }

    private ImmutableArray<FunctionSymbol> ComputeMethods()
    {
        return [.. OriginalDefinition.Methods.Select(x => x.Substitute(PublicSymbol, _specializationContext))];
    }

    public sealed override ImmutableArray<PropertySymbol> Properties
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this => @this.ComputeProperties()); }
    }

    private ImmutableArray<PropertySymbol> ComputeProperties()
    {
        return [.. OriginalDefinition.Properties.Select(x => x.Substitute(PublicSymbol, _specializationContext))];
    }

    public sealed override ImmutableArray<EnumOrdinalSymbol> EnumOrdinals
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this => @this.ComputeEnumOrdinals()); }
    }

    private ImmutableArray<EnumOrdinalSymbol> ComputeEnumOrdinals()
    {
        return [.. OriginalDefinition.EnumOrdinals.Select(x => x.Substitute(PublicSymbol))];
    }

    public sealed override ImmutableArray<ParameterSymbol> AttributeParameters
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this => @this.ComputeAttributeParameters()); }
    }

    public sealed override ImmutableArray<GenericParameterSymbol> GenericParameters
    {
        get
        {
            EnsureMapAndTypeParameters();
            return _genericParameters;
        }
    }

    private ImmutableArray<ParameterSymbol> ComputeAttributeParameters()
    {
        return
        [
            .. OriginalDefinition.AttributeParameters.Select(x => x.Substitute(PublicSymbol, _specializationContext)),
        ];
    }

    public sealed override ImmutableArray<Symbol> GetMembers()
    {
        return LazyComputation.LazyCompute(ref _members, this, static @this => @this.ComputeMembers());
    }

    public sealed override ImmutableArray<Symbol> GetMembers(ReadOnlySpan<char> name)
    {
        return MembersByName.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(name, out var value) ? value : [];
    }

    public sealed override ImmutableArray<Symbol> GetMembers(string name)
    {
        return MembersByName.GetValueOrDefault(name, []);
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

    private FrozenDictionary<string, ImmutableArray<Symbol>> MembersByName
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this => @this.ComputeMembersByName()); }
    }

    private FrozenDictionary<string, ImmutableArray<Symbol>> ComputeMembersByName()
    {
        return GetMembers()
            .AsValueEnumerable()
            .GroupBy(x => x.Name)
            .ToFrozenDictionary(x => x.Key, x => x.ToImmutableArray());
    }

    [MemberNotNull(nameof(_lazyMap))]
    private void EnsureMapAndTypeParameters()
    {
        if (!ImmutableInterlocked.VolatileRead(ref _genericParameters).IsDefault)
        {
            Debug.Assert(_lazyMap is not null);
            return;
        }

        Debug.Assert(ReferenceEquals(ConstructedFrom, PublicSymbol));
        var (newMap, genericParameters) = _inputMap.WithAlphaRename(
            OriginalDefinition,
            PublicSymbol,
            false,
            _specializationContext
        );

        var prevMap = Interlocked.CompareExchange(ref _lazyMap, newMap, null);
        if (prevMap is not null)
        {
            genericParameters = prevMap.SubstituteGenericParameters(
                OriginalDefinition.GenericParameters,
                _specializationContext
            );
        }

        ImmutableInterlocked.InterlockedInitialize(ref _genericParameters, genericParameters);
        Debug.Assert(_lazyMap is not null);
    }

    public bool EqualsSymbolData(ISymbolData other, SymbolCompareKind kind)
    {
        if (other is not (INamedTypeSymbolData and IGenericSymbolData genericSymbolData))
            return false;

        if (OriginalDefinition != other.OriginalDefinition)
            return false;

        if (!Symbol.Equals(ContainingMemberContainer, other.ContainingMemberContainer, kind))
            return false;

        var selfIsDeclaration = ReferenceEquals(PublicSymbol, OriginalDefinition);
        var otherIsDeclaration = ReferenceEquals(other.PublicSymbol, other.OriginalDefinition);
        if (selfIsDeclaration || otherIsDeclaration)
        {
            return selfIsDeclaration && otherIsDeclaration;
        }

        foreach (var (i, param) in GenericArguments.AsValueEnumerable().Index())
        {
            if (!param.Equals(genericSymbolData.GenericArguments[i], kind))
                return false;
        }

        return true;
    }

    public int GetHashCode(SymbolCompareKind kind)
    {
        return ImmutableInterlocked.GetOrAdd(
            ref _cachedHashCodes,
            kind,
            static (k, @this) => @this.ComputeHashCode(k),
            this
        );
    }

    private int ComputeHashCode(SymbolCompareKind kind)
    {
        var hashCode = new HashCode();
        hashCode.Add(OriginalDefinition.GetHashCode(kind));
        hashCode.Add(ContainingSymbol.GetHashCode(kind));

        if (ConstructedFrom == PublicSymbol)
            return hashCode.ToHashCode();

        foreach (var param in GenericArguments)
        {
            hashCode.Add(param.GetHashCode(kind));
        }

        return hashCode.ToHashCode();
    }

    private sealed class SpecializationContext(
        SubstitutedNamedTypeSymbol typeSymbol,
        ISpecializationContext? outerContext
    ) : ISpecializationContext
    {
        private readonly SubstitutedNamedTypeSymbol _typeSymbol = typeSymbol;

        private ConcurrentDictionary<Symbol, Symbol> SymbolMapping
        {
            get
            {
                if (field is not null)
                    return field;

                Interlocked.CompareExchange(
                    ref field,
                    new ConcurrentDictionary<Symbol, Symbol>(ReferenceEqualityComparer.Instance),
                    null
                );
                return field;
            }
        }

        public TSymbol? GetRemappedSymbol<TSymbol>(TSymbol originalSymbol)
            where TSymbol : Symbol
        {
            return originalSymbol switch
            {
                ParameterSymbol { ContainingSymbol: NamedTypeSymbol containingType } paramSymbol
                    when containingType.OriginalDefinition == _typeSymbol.OriginalDefinition => Unsafe.As<TSymbol>(
                    _typeSymbol.AttributeParameters[paramSymbol.Ordinal]
                ),
                VariableSymbol
                {
                    Kind: VariableKind.Class or VariableKind.Instance,
                    ContainingSymbol: NamedTypeSymbol containingType
                } field when containingType.OriginalDefinition == _typeSymbol.OriginalDefinition => (TSymbol)
                    SymbolMapping.GetOrAdd(
                        field,
                        static (field, @this) =>
                        {
                            @this._typeSymbol.EnsureMapAndTypeParameters();
                            return new SubstitutedFieldSymbol(
                                @this._typeSymbol.PublicSymbol,
                                Unsafe.As<VariableSymbol>(field),
                                @this
                            ).PublicSymbol;
                        },
                        this
                    ),
                _ => outerContext?.GetRemappedSymbol(originalSymbol),
            };
        }
    }
}

internal sealed class SubstitutedNestedNamedTypeSymbol(
    NamedTypeSymbol newContainer,
    NamedTypeSymbol underlyingSymbol,
    ISpecializationContext outerContext
)
    : SubstitutedNamedTypeSymbol(
        newContainer,
        underlyingSymbol,
        newContainer.SubstitutionMap.RequireNonNull(),
        outerContext: outerContext
    );
