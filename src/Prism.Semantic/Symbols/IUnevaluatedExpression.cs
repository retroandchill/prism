using Cysharp.Text;

namespace Prism.Semantic.Symbols;

public interface IUnevaluatedExpression
{
    TypeSymbol Type { get; }

    bool ContainsGenericParameters { get; }

    internal ConstantExpression Substitute(AbstractSubstitutionMap map, ISpecializationContext context);

    bool Equals(IUnevaluatedExpression? other, SymbolCompareKind kind);
    int GetHashCode(SymbolCompareKind kind);

    string ToString();

    public void WriteDisplayString(ref Utf16ValueStringBuilder builder);
}
