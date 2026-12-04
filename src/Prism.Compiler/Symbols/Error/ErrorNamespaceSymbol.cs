using System.Collections.Immutable;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;

namespace Prism.Compiler.Symbols.Error;

internal sealed class ErrorNamespaceSymbol : INamespaceSymbolData, IEquatableSymbolData
{
    internal ErrorNamespaceSymbol(string name, Symbol? containingSymbol)
    {
        Name = name;
        ContainingSymbol = containingSymbol;
        PublicSymbol = new NamespaceSymbol(this);
    }

    public NamespaceSymbol PublicSymbol { get; }
    public ImmutableArray<NamespaceSymbol> NestedNamespaces => [];
    public ImmutableArray<NamedTypeSymbol> Types => [];
    public ImmutableArray<TypeAliasSymbol> TypeAliases => [];
    public ImmutableArray<VariableSymbol> GlobalVariables => [];
    public ImmutableArray<FunctionSymbol> Functions => [];
    MemberContainerSymbol IMemberContainerSymbolData.PublicSymbol => PublicSymbol;
    Symbol ISymbolData.PublicSymbol => PublicSymbol;
    public string Name { get; }

    public Symbol? ContainingSymbol { get; }

    public ImmutableArray<Symbol> GetMembers() => [];

    public ImmutableArray<Symbol> GetMembers(ReadOnlySpan<char> name) => [];

    public ImmutableArray<TSymbol> GetMembers<TSymbol>()
        where TSymbol : Symbol => [];

    public ImmutableArray<TSymbol> GetMembers<TSymbol>(ReadOnlySpan<char> name)
        where TSymbol : Symbol => [];

    public NamespaceKind NamespaceKind => NamespaceKind.Assembly;

    public bool EqualsSymbolData(ISymbolData other, SymbolCompareKind kind)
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

    public int GetHashCode(SymbolCompareKind kind)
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
