using System.Collections.Immutable;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;

namespace Prism.Compiler.Symbols.Error;

internal sealed class ErrorFunctionSymbol : IFunctionSymbolData, IEquatableSymbolData
{
    private ErrorFunctionSymbol(string name, Symbol? containingSymbol = null, TypeSymbol? returnType = null)
    {
        Name = name;
        ContainingSymbol = containingSymbol;
        ReturnType = returnType ?? ErrorTypeSymbol.Unnamed.PublicSymbol;
        PublicSymbol = new FunctionSymbol(this);
    }

    private ErrorFunctionSymbol()
        : this("") { }

    public FunctionSymbol PublicSymbol { get; }

    public static readonly ErrorFunctionSymbol Unnamed = new();

    public string Name { get; }
    Symbol ISymbolData.PublicSymbol => PublicSymbol;

    public Symbol? ContainingSymbol { get; }
    public bool IsDefaultDefined => false;
    public bool IsConcrete => true;
    public TypeSymbol ReturnType { get; }
    public ReceiverQualifier ReceiverQualifier => ReceiverQualifier.None;
    public TypeSymbol? ReceiverType => null;
    public ImmutableArray<ParameterSymbol> Parameters => [];
    public FunctionSymbol OriginalDefinition => PublicSymbol;
    public FunctionKind Kind => FunctionKind.Ordinary;
    public AbiKind AbiKind => AbiKind.Internal;
    public bool IsExtern => false;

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
