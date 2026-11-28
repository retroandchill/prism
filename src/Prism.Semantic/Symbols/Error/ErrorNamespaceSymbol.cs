using System.Collections.Immutable;
using Prism.Semantic.Symbols.Data;

namespace Prism.Semantic.Symbols.Error;

internal sealed class ErrorNamespaceSymbol : INamespaceSymbolData
{
    internal ErrorNamespaceSymbol(string name, Symbol? containingSymbol)
    {
        Name = name;
        ContainingSymbol = containingSymbol;
        PublicSymbol = new NamespaceSymbol(this);
    }

    public NamespaceSymbol PublicSymbol { get; }
    MemberContainerSymbol IMemberContainerSymbolData.PublicSymbol => PublicSymbol;
    Symbol ISymbolData.PublicSymbol => PublicSymbol;
    public string Name { get; }

    public Symbol? ContainingSymbol { get; }

    public ImmutableArray<Symbol> GetMembers() => [];

    public ImmutableArray<Symbol> GetMembers(ReadOnlySpan<char> name) => [];

    public NamespaceKind NamespaceKind => NamespaceKind.Assembly;
}
