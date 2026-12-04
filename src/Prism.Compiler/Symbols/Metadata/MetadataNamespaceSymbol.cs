using System.Collections.Frozen;
using System.Collections.Immutable;
using Prism.Diagnostics;
using Prism.Semantic;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;
using Prism.Syntax;
using Prism.Utils;
using ZLinq;
using NamespaceDefinition = Prism.Metadata.Symbols.NamespaceDefinition;

namespace Prism.Compiler.Symbols.Metadata;

internal sealed class MetadataNamespaceSymbol : INamespaceSymbolData, ILocatableSymbolData
{
    private ImmutableArray<Symbol> _members;
    private readonly NamespaceDefinition _definition;
    private readonly MetadataAssemblySymbol _containingAssembly;
    private readonly NamespaceMemberCache _membersCache;

    public MetadataNamespaceSymbol(NamespaceDefinition definition, MetadataAssemblySymbol containingAssembly)
    {
        _definition = definition;
        _containingAssembly = containingAssembly;
        PublicSymbol = new NamespaceSymbol(this);
        _membersCache = new NamespaceMemberCache(PublicSymbol);
    }

    public NamespaceSymbol PublicSymbol { get; }

    public ImmutableArray<NamespaceSymbol> NestedNamespaces
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this =>
            {
                return
                [
                    .. @this._definition.NestedNamespaces.Select(ns => @this._containingAssembly.GetOrAddNamespace(ns)),
                ];
            }); }
    }

    public ImmutableArray<NamedTypeSymbol> Types
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this =>
            {
                return [.. @this._definition.Types.Select(ns => @this._containingAssembly.GetOrAddType(ns))];
            }); }
    }

    public ImmutableArray<TypeAliasSymbol> TypeAliases
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this =>
            {
                return [.. @this._definition.TypeAliases.Select(ns => @this._containingAssembly.GetOrAddTypeAlias(ns))];
            }); }
    }

    public ImmutableArray<VariableSymbol> GlobalVariables
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this =>
            {
                return [.. @this._definition.Variables.Select(ns => @this._containingAssembly.GetOrAddVariable(ns))];
            }); }
    }

    public ImmutableArray<FunctionSymbol> Functions
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this =>
            {
                return [.. @this._definition.Functions.Select(ns => @this._containingAssembly.GetOrAddFunction(ns))];
            }); }
    }

    Symbol ISymbolData.PublicSymbol => PublicSymbol;
    MemberContainerSymbol IMemberContainerSymbolData.PublicSymbol => PublicSymbol;

    public NamespaceKind NamespaceKind => NamespaceKind.Assembly;

    public string Name => _definition.Name;

    public Symbol ContainingSymbol => (Symbol?)ContainingNamespace ?? ContainingAssembly;
    public AssemblySymbol ContainingAssembly => _containingAssembly.PublicSymbol;
    public ImmutableArray<Location> Locations => _containingAssembly.Locations;

    public NamespaceSymbol? ContainingNamespace
    {
        get
        {
            if (_definition.Parent is null)
                return null;

            if (field is not null)
                return field;

            Interlocked.CompareExchange(ref field, _containingAssembly.GetOrAddNamespace(_definition.Parent), null);
            return field;
        }
    }

    public TypeSymbol? ContainingType => null;

    public MemberContainerSymbol? ContainingMemberContainer => ContainingNamespace;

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
        return _membersCache.GetMembers<TSymbol>();
    }

    public ImmutableArray<TSymbol> GetMembers<TSymbol>(ReadOnlySpan<char> name)
        where TSymbol : Symbol
    {
        return _membersCache.GetMembersByName<TSymbol>(name);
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

    private ImmutableArray<Symbol> ComputeMembers()
    {
        return NestedNamespaces
            .CastArray<Symbol>()
            .AsValueEnumerable()
            .Concat(Types.CastArray<Symbol>().AsValueEnumerable())
            .Concat(TypeAliases.CastArray<Symbol>().AsValueEnumerable())
            .Concat(GlobalVariables.CastArray<Symbol>().AsValueEnumerable())
            .Concat(Functions.CastArray<Symbol>().AsValueEnumerable())
            .ToImmutableArray();
    }

    private FrozenDictionary<string, ImmutableArray<Symbol>> ComputeMembersByName()
    {
        return GetMembers()
            .AsValueEnumerable()
            .GroupBy(x => x.Name)
            .ToFrozenDictionary(x => x.Key, x => x.ToImmutableArray());
    }
}
