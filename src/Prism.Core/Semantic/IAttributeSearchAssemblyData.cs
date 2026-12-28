using Prism.Symbols;
using Prism.Symbols.Data;

namespace Prism.Semantic;

internal interface IAttributeSearchAssemblyData : IAssemblySymbolData
{
    NamedTypeSymbol? GetDeclaredWellKnownAttributeType(WellKnownAttribute attribute);
}

internal static class AttributeSearchAssemblyDataExtensions
{
    extension(AssemblySymbol symbol)
    {
        public NamedTypeSymbol? GetStdLibWellKnownAttributeType(WellKnownAttribute attribute)
        {
            return symbol.StandardLibrary.GetDeclaredWellKnownAttributeType(attribute);
        }

        private NamedTypeSymbol? GetDeclaredWellKnownAttributeType(WellKnownAttribute attribute)
        {
            return symbol.Data is IAttributeSearchAssemblyData data
                ? data.GetDeclaredWellKnownAttributeType(attribute)
                : null;
        }
    }
}
