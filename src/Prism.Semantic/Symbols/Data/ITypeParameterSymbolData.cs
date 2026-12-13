using System.Collections.Immutable;

namespace Prism.Semantic.Symbols.Data;

internal interface ITypeParameterSymbolData : ITypeSymbolData, IGenericParameterSymbolData
{
    new TypeParameterSymbol PublicSymbol { get; }

    new TypeParameterSymbol OriginalDefinition => PublicSymbol;

    ImmutableArray<TypeSymbol> ConstraintTypes { get; }
}
