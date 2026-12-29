using ConstantValue = Prism.Semantic.Constants.ConstantValue;

namespace Prism.Symbols.Error;

internal sealed class ErrorFieldSymbol : VariableSymbol
{
    internal ErrorFieldSymbol(string name, NamedTypeSymbol containingSymbol)
    {
        Name = name;
        ContainingType = containingSymbol;
    }

    public override string Name { get; }

    public override Symbol ContainingSymbol => ContainingType;
    public override MemberContainerSymbol? ContainingMemberContainer => ContainingType;
    public override NamedTypeSymbol ContainingType { get; }
    public override TypeSymbol Type => ErrorTypeSymbol.Unnamed;
    public override bool IsMutable => false;
    public override VariableKind Kind => VariableKind.Instance;
    public override bool HasInitializer => false;
    public override ConstantValue? ConstantValue => null;

    protected override bool EqualsCore(Symbol other, SymbolCompareKind kind)
    {
        return other is ErrorTypeSymbol && other.Name == Name && ContainingSymbol.Equals(other.ContainingSymbol, kind);
    }

    public override int GetHashCode(SymbolCompareKind kind)
    {
        var hashCode = new HashCode();
        hashCode.Add(Name);
        hashCode.Add(ContainingSymbol.GetHashCode(kind));
        return hashCode.ToHashCode();
    }
}
