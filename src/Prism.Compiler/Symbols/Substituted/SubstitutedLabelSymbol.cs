using Prism.Compiler.Symbols.Wrapped;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;

namespace Prism.Compiler.Symbols.Substituted;

internal sealed class SubstitutedLabelSymbol(LabelSymbol underlyingSymbol, FunctionSymbol containingFunction)
    : WrappedLabelSymbol(underlyingSymbol),
        IEquatableSymbolData
{
    protected override Symbol GetOriginalDefinition()
    {
        return UnderlyingSymbol;
    }

    public override Symbol ContainingSymbol => ContainingFunction;

    public override FunctionSymbol ContainingFunction { get; } = containingFunction;

    public bool EqualsSymbolData(ISymbolData other, SymbolCompareKind kind)
    {
        if (ReferenceEquals(this, other))
            return true;

        return other is SubstitutedLabelSymbol otherLabel
            && OriginalDefinition.Equals(otherLabel.OriginalDefinition, kind)
            && ContainingFunction.Equals(otherLabel.ContainingFunction, kind);
    }

    public int GetHashCode(SymbolCompareKind kind)
    {
        return HashCode.Combine(ContainingFunction.GetHashCode(kind), OriginalDefinition.GetHashCode(kind));
    }
}
