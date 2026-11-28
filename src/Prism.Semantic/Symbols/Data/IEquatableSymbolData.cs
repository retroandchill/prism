namespace Prism.Semantic.Symbols.Data;

internal interface IEquatableSymbolData : ISymbolData
{
    bool EqualsSymbolData(ISymbolData other, SymbolCompareKind kind);
    int GetHashCode(SymbolCompareKind kind);
}
