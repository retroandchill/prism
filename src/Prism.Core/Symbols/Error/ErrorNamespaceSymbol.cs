using System.Collections.Immutable;

namespace Prism.Symbols.Error;

internal sealed class ErrorNamespaceSymbol : NamespaceSymbol
{
    internal ErrorNamespaceSymbol(string name, Symbol? containingSymbol)
    {
        Name = name;
        ContainingSymbol = containingSymbol;
    }

    public override string Name { get; }
    public override Symbol? ContainingSymbol { get; }

    public override ImmutableArray<NamespaceSymbol> NestedNamespaces => [];
    public override ImmutableArray<NamedTypeSymbol> Types => [];
    public override ImmutableArray<TypeAliasSymbol> TypeAliases => [];
    public override ImmutableArray<VariableSymbol> GlobalVariables => [];
    public override ImmutableArray<FunctionSymbol> Functions => [];

    public override ImmutableArray<Symbol> GetMembers() => [];

    public override ImmutableArray<Symbol> GetMembers(ReadOnlySpan<char> name) => [];

    public override ImmutableArray<TSymbol> GetMembers<TSymbol>() => [];

    public override ImmutableArray<TSymbol> GetMembers<TSymbol>(ReadOnlySpan<char> name) => [];

    public override NamespaceKind NamespaceKind => NamespaceKind.Assembly;

    protected override bool EqualsCore(Symbol other, SymbolCompareKind kind)
    {
        return other is ErrorTypeSymbol && other.Name == Name && CompareContainingSymbols();

        bool CompareContainingSymbols()
        {
            if (ContainingSymbol is null)
            {
                return other.ContainingSymbol is null;
            }

            return ContainingSymbol.Equals(other.ContainingSymbol, kind);
        }
    }

    public override int GetHashCode(SymbolCompareKind kind)
    {
        var hashCode = new HashCode();
        hashCode.Add(Name);
        if (ContainingSymbol is not null)
        {
            hashCode.Add(ContainingSymbol.GetHashCode(kind));
        }

        return hashCode.ToHashCode();
    }
}
