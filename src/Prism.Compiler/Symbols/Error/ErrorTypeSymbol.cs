using System.Collections.Immutable;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;

namespace Prism.Compiler.Symbols.Error;

internal sealed class ErrorTypeSymbol : INamedTypeSymbolData, IEquatableSymbolData
{
    internal ErrorTypeSymbol(string name, Symbol? containingSymbol = null, SpecialType specialType = SpecialType.None)
    {
        Name = name;
        ContainingSymbol = containingSymbol;
        SpecialType = specialType;
        PublicSymbol = new NamedTypeSymbol(this);
    }

    private ErrorTypeSymbol()
        : this("<Error>") { }

    public NamedTypeSymbol PublicSymbol { get; }
    public string Name { get; }
    Symbol ISymbolData.PublicSymbol => PublicSymbol;

    TypeSymbol ITypeSymbolData.PublicSymbol => PublicSymbol;

    public Symbol? ContainingSymbol { get; }

    public SpecialType SpecialType { get; }

    public NamedTypeKind Kind => NamedTypeKind.Class;
    public ImmutableArray<NamedTypeSymbol> NestedTypes => [];
    public ImmutableArray<TypeAliasSymbol> TypeAliases => [];
    public ImmutableArray<VariableSymbol> Fields => [];
    public ImmutableArray<FunctionSymbol> Methods => [];

    public ImmutableArray<NamedTypeSymbol> LookupNestedTypes(string name) => [];

    public ImmutableArray<TypeAliasSymbol> LookupTypeAliases(string name) => [];

    public ImmutableArray<VariableSymbol> LookupFields(string name) => [];

    public ImmutableArray<FunctionSymbol> LookupMethods(string name) => [];

    public static readonly ErrorTypeSymbol Unnamed = new();

    public bool IsErrorType => true;

    public bool IsDynamicallySized => false;
    public bool IsDefaultConstructible => false;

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
