namespace Prism.Semantic.Symbols.Data;

internal interface ITypeAliasSymbolData : ITypeSymbolData
{
    new TypeAliasSymbol PublicSymbol { get; }

    TypeSymbol AliasedType { get; }

    new TypeAliasSymbol OriginalDefinition => PublicSymbol;
}
