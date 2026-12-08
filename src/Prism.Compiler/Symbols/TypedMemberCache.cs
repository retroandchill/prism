// @file TypedSymbolCache.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Prism.Semantic.Symbols;
using ZLinq;

namespace Prism.Compiler.Symbols;

internal abstract class TypedMemberCache
{
    private readonly ConcurrentDictionary<Type, object> _cachedSymbols = new();

    private sealed class CacheEntry<TSymbol>
        where TSymbol : Symbol
    {
        public required ImmutableArray<TSymbol> Members { get; init; }
        public required FrozenDictionary<string, ImmutableArray<TSymbol>> MembersByName { get; init; }

        public static readonly CacheEntry<TSymbol> Empty = new() { Members = [], MembersByName = [] };
    }

    public ImmutableArray<TSymbol> GetMembers<TSymbol>()
        where TSymbol : Symbol
    {
        return GetEntry<TSymbol>().Members;
    }

    public ImmutableArray<TSymbol> GetMembersByName<TSymbol>(ReadOnlySpan<char> name)
        where TSymbol : Symbol
    {
        var cacheEntry = GetEntry<TSymbol>();
        var lookup = cacheEntry.MembersByName.GetAlternateLookup<ReadOnlySpan<char>>();
        return lookup.TryGetValue(name, out var members) ? members : [];
    }

    private CacheEntry<TSymbol> GetEntry<TSymbol>()
        where TSymbol : Symbol
    {
        var cacheEntry = _cachedSymbols.GetOrAdd(
            typeof(TSymbol),
            static (_, @this) => @this.CreateCacheEntry<TSymbol>(),
            this
        );
        return Unsafe.As<CacheEntry<TSymbol>>(cacheEntry);
    }

    private CacheEntry<TSymbol> CreateCacheEntry<TSymbol>()
        where TSymbol : Symbol
    {
        var members = CreateMembers<TSymbol>();
        if (members.IsEmpty)
        {
            return CacheEntry<TSymbol>.Empty;
        }

        return new CacheEntry<TSymbol>
        {
            Members = members,
            MembersByName = members
                .AsValueEnumerable()
                .GroupBy(m => m.Name)
                .ToFrozenDictionary(x => x.Key, x => x.ToImmutableArray()),
        };
    }

    protected abstract ImmutableArray<TSymbol> CreateMembers<TSymbol>()
        where TSymbol : Symbol;
}

internal sealed class NamedTypeMemberCache(NamedTypeSymbol symbol) : TypedMemberCache
{
    private static class MemberAccessor<TSymbol>
        where TSymbol : Symbol
    {
        public static readonly Func<NamedTypeSymbol, ImmutableArray<TSymbol>> Get = Create();

        private static Func<NamedTypeSymbol, ImmutableArray<TSymbol>> Create()
        {
            if (typeof(TSymbol) == typeof(NamedTypeSymbol))
                return static s => s.NestedTypes.CastArray<TSymbol>();

            if (typeof(TSymbol) == typeof(TypeAliasSymbol))
                return static s => s.TypeAliases.CastArray<TSymbol>();

            if (typeof(TSymbol) == typeof(TypeSymbol) || typeof(TSymbol) == typeof(MemberContainerSymbol))
                return static s => s.NestedTypes.CastArray<TSymbol>().AddRange(s.TypeAliases.CastArray<TSymbol>());

            if (typeof(TSymbol) == typeof(VariableSymbol))
                return static s => s.Fields.CastArray<TSymbol>();

            if (typeof(TSymbol) == typeof(FunctionSymbol))
                return static s => s.Methods.CastArray<TSymbol>();

            if (typeof(TSymbol) == typeof(EnumOrdinalSymbol))
                return static s => s.EnumOrdinals.CastArray<TSymbol>();

            if (typeof(TSymbol) == typeof(PropertySymbol))
                return static s => s.Properties.CastArray<TSymbol>();

            if (typeof(TSymbol) == typeof(ParameterSymbol))
                return static s => s.AttributeParameters.CastArray<TSymbol>();

            if (typeof(TSymbol) == typeof(ValueSymbol))
                return static s =>
                    s.Fields.AsValueEnumerable()
                        .Cast<TSymbol>()
                        .Concat(s.Properties.CastArray<TSymbol>().AsValueEnumerable())
                        .Concat(s.AttributeParameters.CastArray<TSymbol>().AsValueEnumerable())
                        .ToImmutableArray();

            return static _ => [];
        }
    }

    protected override ImmutableArray<TSymbol> CreateMembers<TSymbol>()
    {
        return MemberAccessor<TSymbol>.Get(symbol);
    }
}

internal sealed class NamespaceMemberCache(NamespaceSymbol symbol) : TypedMemberCache
{
    private static class MemberAccessor<TSymbol>
        where TSymbol : Symbol
    {
        public static readonly Func<NamespaceSymbol, ImmutableArray<TSymbol>> Get = Create();

        private static Func<NamespaceSymbol, ImmutableArray<TSymbol>> Create()
        {
            if (typeof(TSymbol) == typeof(NamespaceSymbol))
                return static s => s.NestedNamespaces.CastArray<TSymbol>();

            if (typeof(TSymbol) == typeof(NamedTypeSymbol))
                return static s => s.Types.CastArray<TSymbol>();

            if (typeof(TSymbol) == typeof(TypeAliasSymbol))
                return static s => s.TypeAliases.CastArray<TSymbol>();

            if (typeof(TSymbol) == typeof(TypeSymbol))
                return static s => s.Types.CastArray<TSymbol>().AddRange(s.TypeAliases.CastArray<TSymbol>());

            if (typeof(TSymbol) == typeof(MemberContainerSymbol))
                return static s =>
                    s.NestedNamespaces.CastArray<TSymbol>()
                        .AsValueEnumerable()
                        .Concat(s.Types.CastArray<TSymbol>().AsValueEnumerable())
                        .Concat(s.TypeAliases.CastArray<TSymbol>().AsValueEnumerable())
                        .ToImmutableArray();

            if (typeof(TSymbol) == typeof(VariableSymbol) || typeof(TSymbol) == typeof(ValueSymbol))
                return static s => s.GlobalVariables.CastArray<TSymbol>();

            if (typeof(TSymbol) == typeof(FunctionSymbol))
                return static s => s.Functions.CastArray<TSymbol>();

            return static _ => [];
        }
    }

    protected override ImmutableArray<TSymbol> CreateMembers<TSymbol>()
    {
        return MemberAccessor<TSymbol>.Get(symbol);
    }
}
