using Prism.Compiler.Symbols;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;

namespace Prism.Compiler.Semantic;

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
