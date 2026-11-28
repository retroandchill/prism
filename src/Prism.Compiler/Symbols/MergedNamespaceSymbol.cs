using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Diagnostics;
using Prism.Semantic;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;
using Prism.Syntax;
using ZLinq;

namespace Prism.Compiler.Symbols;

internal sealed class MergedNamespaceSymbol
    : INamespaceSymbolData,
        ICompletableSymbolData,
        ILocatableSymbolData
{
    private readonly ImmutableArray<NamespaceSymbol> _namespaces;
    private ImmutableArray<Symbol> _members;
    private readonly ConcurrentDictionary<string, ImmutableArray<Symbol>> _nameToMembers = new();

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
        PublicSymbol = new NamespaceSymbol(this);
    }

    public string Name => _namespaces[0].Name;

    Symbol ISymbolData.PublicSymbol => PublicSymbol;

    MemberContainerSymbol IMemberContainerSymbolData.PublicSymbol => PublicSymbol;

    public NamespaceSymbol PublicSymbol { get; }

    public Symbol? ContainingSymbol { get; }

    public static NamespaceSymbol Create(
        Compilation compilation,
        NamespaceSymbol? containingSymbol,
        ImmutableArray<NamespaceSymbol> namespaces
    )
    {
        Debug.Assert(!namespaces.IsDefaultOrEmpty, "Cannot merge an empty set of namespaces");

        if (namespaces.Length == 1)
            return namespaces[0];

        return new MergedNamespaceSymbol(containingSymbol, compilation, namespaces).PublicSymbol;
    }

    public ImmutableArray<Location> Locations
    {
        get
        {
            if (!field.IsDefault)
                return field;

            ImmutableInterlocked.InterlockedCompareExchange(
                ref field,
                [
                    .. _namespaces
                        .AsValueEnumerable()
                        .SelectMany(x => x.Locations.AsValueEnumerable()),
                ],
                default
            );
            return field;
        }
    }

    public ImmutableArray<SyntaxReference> DeclaringSyntaxReferences
    {
        get
        {
            if (!field.IsDefault)
                return field;

            ImmutableInterlocked.InterlockedCompareExchange(
                ref field,
                [
                    .. _namespaces
                        .AsValueEnumerable()
                        .SelectMany(x => x.DeclaringSyntaxReferences.AsValueEnumerable()),
                ],
                default
            );
            return field;
        }
    }

    public ImmutableArray<Symbol> GetMembers()
    {
        if (!_members.IsDefault)
            return _members;

        var namespaceGroups = _namespaces
            .AsValueEnumerable()
            .SelectMany(x => x.GetMembers().AsValueEnumerable())
            .OfType<NamespaceSymbol>()
            .GroupBy(x => x.Name)
            .ToDictionary(x => x.Key, x => x.ToImmutableArray());

        var emittedNamespaces = new HashSet<string>();
        var mergedMembers = ImmutableArray.CreateBuilder<Symbol>();

        foreach (
            var member in _namespaces
                .AsValueEnumerable()
                .SelectMany(x => x.GetMembers().AsValueEnumerable())
        )
        {
            if (member is NamespaceSymbol ns)
            {
                if (emittedNamespaces.Add(ns.Name))
                {
                    mergedMembers.Add(
                        Create(ContainingCompilation, PublicSymbol, namespaceGroups[ns.Name])
                    );
                }

                continue;
            }

            mergedMembers.Add(member);
        }

        ImmutableInterlocked.InterlockedCompareExchange(
            ref _members,
            mergedMembers.DrainToImmutable(),
            default
        );
        return _members;
    }

    public ImmutableArray<Symbol> GetMembers(string name)
    {
        return _nameToMembers.GetOrAdd(name, static (n, self) => self.ComputeMembers(n), this);
    }

    public ImmutableArray<Symbol> GetMembers(ReadOnlySpan<char> name)
    {
        var lookup = _nameToMembers.GetAlternateLookup<ReadOnlySpan<char>>();
        return lookup.TryGetValue(name, out var symbols) ? symbols : GetMembers(name.ToString());
    }

    private ImmutableArray<Symbol> ComputeMembers(string name)
    {
        using var foundSymbols = _namespaces
            .AsValueEnumerable()
            .SelectMany(x => x.GetMembers(name).AsValueEnumerable())
            .ToArrayPool();

        var namespaces = foundSymbols
            .Span.AsValueEnumerable()
            .OfType<NamespaceSymbol>()
            .ToImmutableArray();

        var allSymbols = ImmutableArray.CreateBuilder<Symbol>(foundSymbols.Size);
        var namespacesMerged = false;
        foreach (var symbol in foundSymbols.Span)
        {
            if (symbol is NamespaceSymbol)
            {
                if (namespacesMerged)
                    continue;

                var mergedNamespace = Create(ContainingCompilation, PublicSymbol, namespaces);
                allSymbols.Add(mergedNamespace);
                namespacesMerged = true;
            }
            else
            {
                allSymbols.Add(symbol);
            }
        }

        return allSymbols.DrainToImmutable();
    }

    public NamespaceKind NamespaceKind => NamespaceKind.Compilation;
    public Compilation ContainingCompilation { get; }

    public void ForceComplete(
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

    public bool IsComplete(CompletionPart part)
    {
        return _namespaces.All(ns => ns.IsComplete(part));
    }
}
