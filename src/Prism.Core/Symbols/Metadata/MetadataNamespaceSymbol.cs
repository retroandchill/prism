using System.Collections.Frozen;
using System.Collections.Immutable;
using Prism.Utils;
using ZLinq;
using NamespaceDefinition = Prism.Metadata.Symbols.NamespaceDefinition;

namespace Prism.Symbols.Metadata;

internal sealed class MetadataNamespaceSymbol : NamespaceSymbol
{
    private ImmutableArray<Symbol> _members;
    private readonly NamespaceDefinition _definition;
    private readonly MetadataAssemblySymbol _containingAssembly;
    private readonly NamespaceMemberCache _membersCache;

    public MetadataNamespaceSymbol(NamespaceDefinition definition, MetadataAssemblySymbol containingAssembly)
    {
        _definition = definition;
        _containingAssembly = containingAssembly;
        _membersCache = new NamespaceMemberCache(this);
    }

    public override ImmutableArray<NamespaceSymbol> NestedNamespaces
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this =>
            {
                return
                [
                    .. @this._definition.NestedNamespaces.Select(ns => @this._containingAssembly.GetOrAddNamespace(ns)),
                ];
            }); }
    }

    public override ImmutableArray<NamedTypeSymbol> Types
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this =>
            {
                return [.. @this._definition.Types.Select(ns => @this._containingAssembly.GetOrAddType(ns))];
            }); }
    }

    public override ImmutableArray<TypeAliasSymbol> TypeAliases
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this =>
            {
                return [.. @this._definition.TypeAliases.Select(ns => @this._containingAssembly.GetOrAddTypeAlias(ns))];
            }); }
    }

    public override ImmutableArray<VariableSymbol> GlobalVariables
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this =>
            {
                return [.. @this._definition.Variables.Select(ns => @this._containingAssembly.GetOrAddVariable(ns))];
            }); }
    }

    public override ImmutableArray<FunctionSymbol> Functions
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this =>
            {
                return [.. @this._definition.Functions.Select(ns => @this._containingAssembly.GetOrAddFunction(ns))];
            }); }
    }

    public override NamespaceKind NamespaceKind => NamespaceKind.Assembly;

    public override string Name => _definition.Name;

    public override Symbol ContainingSymbol => (Symbol?)ContainingNamespace ?? ContainingAssembly;
    public override AssemblySymbol ContainingAssembly => _containingAssembly;
    public override ImmutableArray<Location> Locations => _containingAssembly.Locations;

    public override NamespaceSymbol? ContainingNamespace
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

    public override NamedTypeSymbol? ContainingType => null;

    public override MemberContainerSymbol? ContainingMemberContainer => ContainingNamespace;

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
        return _membersCache.GetMembers<TSymbol>();
    }

    public override ImmutableArray<TSymbol> GetMembers<TSymbol>(ReadOnlySpan<char> name)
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
