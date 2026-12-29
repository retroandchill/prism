using System.Collections.Immutable;

namespace Prism.Symbols.Error;

internal sealed class ErrorFunctionSymbol : FunctionSymbol
{
    private ErrorFunctionSymbol(string name, Symbol? containingSymbol = null, TypeSymbol? returnType = null)
    {
        Name = name;
        ContainingSymbol = containingSymbol;
        ReturnType = returnType ?? ErrorTypeSymbol.Unnamed;
    }

    private ErrorFunctionSymbol()
        : this("") { }

    public static readonly ErrorFunctionSymbol Unnamed = new();

    public override string Name { get; }

    public override Symbol? ContainingSymbol { get; }
    public override bool IsDefaultDefined => false;
    public override bool IsConcrete => true;
    public override TypeSymbol ReturnType { get; }
    public override ReceiverQualifier ReceiverQualifier => ReceiverQualifier.None;
    public override TypeSymbol? ReceiverType => null;
    public override ImmutableArray<ParameterSymbol> Parameters => [];
    public override FunctionKind Kind => FunctionKind.Ordinary;
    public override AbiKind AbiKind => AbiKind.Internal;
    public override bool IsExtern => false;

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
