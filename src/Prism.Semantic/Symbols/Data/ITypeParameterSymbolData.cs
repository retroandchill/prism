namespace Prism.Semantic.Symbols.Data;

internal interface ITypeParameterSymbolData : ITypeSymbolData
{
    new TypeParameterSymbol PublicSymbol { get; }

    new TypeParameterSymbol OriginalDefinition => PublicSymbol;
}
