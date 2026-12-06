using System.Diagnostics;
using Prism.Compiler.Symbols;
using Prism.Semantic.Symbols;

namespace Prism.Compiler.Binding;

internal static class AccessCheck
{
    public static bool IsSymbolAccessible(Symbol symbol, AssemblySymbol within)
    {
        return IsSymbolAccessibleCore(symbol, within, null, out _, within.DeclaringCompilation);
    }

    private static bool IsSymbolAccessibleCore(
        Symbol symbol,
        Symbol within,
        TypeSymbol? throughType,
        out bool failedThroughTypeCheck,
        Compilation? compilation
    )
    {
        while (true)
        {
            Debug.Assert(within.IsDefinition);
            Debug.Assert(within is NamedTypeSymbol or AssemblySymbol);

            switch (symbol)
            {
                case ArrayTypeSymbol { ElementType: var element }:
                    symbol = element;
                    throughType = null;
                    continue;
                case ReferenceTypeSymbol { ReferencedType: var referenced }:
                    symbol = referenced;
                    throughType = null;
                    continue;
                case NullableTypeSymbol { ElementType: var element }:
                    symbol = element;
                    throughType = null;
                    continue;
                case NamedTypeSymbol namedType:
                    return IsNamedTypeAccessible(namedType, within, null, out failedThroughTypeCheck, compilation);
                case TypeAliasSymbol { AliasedType: var aliased }:
                    symbol = aliased;
                    throughType = null;
                    continue;
                case FunctionSymbol or VariableSymbol { IsLocal: false }:
                    if (!symbol.RequiresInstanceReceiver)
                    {
                        throughType = null;
                    }

                    return IsMemberAccessible(symbol, within, throughType, out failedThroughTypeCheck, compilation);
                default:
                    failedThroughTypeCheck = false;
                    return true;
            }
        }
    }
}
