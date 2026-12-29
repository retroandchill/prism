using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using Prism.Syntax;
using Prism.Utils;
using ZLinq;

namespace Prism.Symbols;

internal sealed class MergedNamespaceSymbol : NamespaceSymbol
{
    private readonly ImmutableArray<NamespaceSymbol> _namespaces;
    private ImmutableArray<Symbol> _members;
    private FrozenDictionary<string, ImmutableArray<Symbol>>? _nameToMembers;
    private NamespaceMemberCache _memberCache;

    private MergedNamespaceSymbol(
        Symbol? containingSymbol,
        Compilation compilation,
        ImmutableArray<NamespaceSymbol> namespaces
    )
    {
        Debug.Assert(namespaces.Length > 0, "Cannot merge an empty set of namespaces");
        ContainingCompilation = compilation;
        ContainingSymbol = containingSymbol;
        _namespaces = namespaces;
        _memberCache = new NamespaceMemberCache(this);
    }

    public override string Name => _namespaces[0].Name;

    public override ImmutableArray<NamespaceSymbol> NestedNamespaces
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this => @this.ComputeNestedNamespaces()); }
    }

    private ImmutableArray<NamespaceSymbol> ComputeNestedNamespaces()
    {
        var namespaceGroups = _namespaces
            .AsValueEnumerable()
            .SelectMany(x => x.NestedNamespaces.AsValueEnumerable())
            .GroupBy(x => x.Name)
            .ToDictionary(x => x.Key, x => x.ToImmutableArray());

        var emittedNamespaces = new HashSet<string>();
        var mergedMembers = ImmutableArray.CreateBuilder<NamespaceSymbol>();

        foreach (var member in _namespaces.AsValueEnumerable().SelectMany(x => x.NestedNamespaces.AsValueEnumerable()))
        {
            if (emittedNamespaces.Add(member.Name))
            {
                mergedMembers.Add(Create(ContainingCompilation, this, namespaceGroups[member.Name]));
            }
        }

        return mergedMembers.DrainToImmutable();
    }

    public override ImmutableArray<NamedTypeSymbol> Types
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this =>
            {
                return @this
                    ._namespaces.AsValueEnumerable()
                    .SelectMany(x => x.Types.AsValueEnumerable())
                    .ToImmutableArray();
            }); }
    }

    public override ImmutableArray<TypeAliasSymbol> TypeAliases
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this =>
            {
                return @this
                    ._namespaces.AsValueEnumerable()
                    .SelectMany(x => x.TypeAliases.AsValueEnumerable())
                    .ToImmutableArray();
            }); }
    }

    public override ImmutableArray<VariableSymbol> GlobalVariables
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this =>
            {
                return @this
                    ._namespaces.AsValueEnumerable()
                    .SelectMany(x => x.GlobalVariables.AsValueEnumerable())
                    .ToImmutableArray();
            }); }
    }
    public override ImmutableArray<FunctionSymbol> Functions
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this =>
            {
                return @this
                    ._namespaces.AsValueEnumerable()
                    .SelectMany(x => x.Functions.AsValueEnumerable())
                    .ToImmutableArray();
            }); }
    }

    public override Symbol? ContainingSymbol { get; }

    public static NamespaceSymbol Create(
        Compilation compilation,
        NamespaceSymbol? containingSymbol,
        ImmutableArray<NamespaceSymbol> namespaces
    )
    {
        Debug.Assert(!namespaces.IsDefaultOrEmpty, "Cannot merge an empty set of namespaces");

        if (namespaces.Length == 1)
            return namespaces[0];

        return new MergedNamespaceSymbol(containingSymbol, compilation, namespaces);
    }

    public override ImmutableArray<Location> Locations
    {
        get
        {
            if (!field.IsDefault)
                return field;

            ImmutableInterlocked.InterlockedCompareExchange(
                ref field,
                [.. _namespaces.AsValueEnumerable().SelectMany(x => x.Locations.AsValueEnumerable())],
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
                [.. _namespaces.AsValueEnumerable().SelectMany(x => x.DeclaringSyntaxReferences.AsValueEnumerable())],
                default
            );
            return field;
        }
    }

    public override ImmutableArray<Symbol> GetMembers()
    {
        if (!_members.IsDefault)
            return _members;

        var newMembers = NestedNamespaces
            .CastArray<Symbol>()
            .AsValueEnumerable()
            .Concat(Types.CastArray<Symbol>().AsValueEnumerable())
            .Concat(TypeAliases.CastArray<Symbol>().AsValueEnumerable())
            .Concat(GlobalVariables.CastArray<Symbol>().AsValueEnumerable())
            .Concat(Functions.CastArray<Symbol>().AsValueEnumerable())
            .ToImmutableArray();
        ImmutableInterlocked.InterlockedCompareExchange(ref _members, newMembers, default);
        return _members;
    }

    public override ImmutableArray<Symbol> GetMembers(string name)
    {
        EnsureNameToMembers();
        return _nameToMembers.GetValueOrDefault(name, []);
    }

    public override ImmutableArray<Symbol> GetMembers(ReadOnlySpan<char> name)
    {
        EnsureNameToMembers();
        var lookup = _nameToMembers.GetAlternateLookup<ReadOnlySpan<char>>();
        return lookup.TryGetValue(name, out var symbols) ? symbols : [];
    }

    [MemberNotNull(nameof(_nameToMembers))]
    private void EnsureNameToMembers()
    {
        if (_nameToMembers is not null)
            return;

        var mapping = GetMembers()
            .AsValueEnumerable()
            .GroupBy(x => x.Name)
            .ToFrozenDictionary(x => x.Key, x => x.ToImmutableArray());

        Interlocked.CompareExchange(ref _nameToMembers, mapping, null);
    }

    public override ImmutableArray<TSymbol> GetMembers<TSymbol>()
    {
        return _memberCache.GetMembers<TSymbol>();
    }

    public override ImmutableArray<TSymbol> GetMembers<TSymbol>(ReadOnlySpan<char> name)
    {
        return _memberCache.GetMembersByName<TSymbol>(name);
    }

    public override NamespaceKind NamespaceKind => NamespaceKind.Compilation;
    public Compilation ContainingCompilation { get; }

    private protected override bool IsCompletable => true;

    internal override void ForceComplete(
        SourceLocation? location,
        Predicate<Symbol>? filter,
        CancellationToken cancellationToken
    )
    {
        foreach (var ns in _namespaces)
        {
            ns.ForceComplete(location, filter, cancellationToken);
        }
    }

    internal override bool IsComplete(CompletionPart part)
    {
        return _namespaces.All(ns => ns.IsComplete(part));
    }
}
