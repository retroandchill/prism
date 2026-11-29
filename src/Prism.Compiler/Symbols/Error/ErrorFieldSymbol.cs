using Prism.Constants;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;

namespace Prism.Compiler.Symbols.Error;

internal sealed class ErrorFieldSymbol : IVariableSymbolData, IEquatableSymbolData
{
    internal ErrorFieldSymbol(string name, TypeSymbol containingSymbol)
    {
        Name = name;
        ContainingType = containingSymbol;
        PublicSymbol = new VariableSymbol(this);
    }

    public VariableSymbol PublicSymbol { get; }
    Symbol ISymbolData.PublicSymbol => PublicSymbol;
    ValueSymbol IValueSymbolData.PublicSymbol => PublicSymbol;

    public string Name { get; }

    public Symbol ContainingSymbol => ContainingType;
    public MemberContainerSymbol? ContainingMemberContainer => ContainingType;
    public TypeSymbol ContainingType { get; }
    public TypeSymbol Type => ErrorTypeSymbol.Unnamed.PublicSymbol;
    public bool IsMutable => false;
    public VariableKind Kind => VariableKind.Instance;
    public bool HasInitializer => false;
    public ConstantValue? ConstantValue => null;

    public bool EqualsSymbolData(ISymbolData other, SymbolCompareKind kind)
    {
        return other is ErrorTypeSymbol && other.Name == Name && ContainingSymbol.Equals(other.ContainingSymbol, kind);
    }

    public int GetHashCode(SymbolCompareKind kind)
    {
        var hashCode = new HashCode();
        hashCode.Add(Name);
        hashCode.Add(ContainingSymbol.GetHashCode(kind));
        return hashCode.ToHashCode();
    }
}
