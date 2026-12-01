using Prism.Semantic.Symbols;

namespace Prism.Semantic;

public interface ISpecializationContext
{
    TSymbol? GetRemappedSymbol<TSymbol>(TSymbol originalSymbol)
        where TSymbol : Symbol;
}

public static class SpecializationContextExtensions
{
    public static TSymbol GetRemappedSymbolOrSelf<TSymbol>(this ISpecializationContext context, TSymbol originalSymbol)
        where TSymbol : Symbol
    {
        return context.GetRemappedSymbol(originalSymbol) ?? originalSymbol;
    }
}
