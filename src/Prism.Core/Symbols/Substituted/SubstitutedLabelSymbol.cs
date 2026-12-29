using Prism.Symbols.Wrapped;

namespace Prism.Symbols.Substituted;

internal sealed class SubstitutedLabelSymbol(LabelSymbol underlyingSymbol, FunctionSymbol containingFunction)
    : WrappedLabelSymbol(underlyingSymbol)
{
    protected override Symbol GetOriginalDefinition()
    {
        return UnderlyingSymbol;
    }

    public override FunctionSymbol ContainingFunction { get; } = containingFunction;

    protected override bool EqualsCore(Symbol other, SymbolCompareKind kind)
    {
        return other is SubstitutedLabelSymbol otherLabel
            && OriginalDefinition.Equals(otherLabel.OriginalDefinition, kind)
            && ContainingFunction.Equals(otherLabel.ContainingFunction, kind);
    }

    public override int GetHashCode(SymbolCompareKind kind)
    {
        return HashCode.Combine(ContainingFunction.GetHashCode(kind), OriginalDefinition.GetHashCode(kind));
    }
}
