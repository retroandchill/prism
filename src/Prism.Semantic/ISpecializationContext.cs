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

public sealed class PassthroughSpecializationContext : ISpecializationContext
{
    public static readonly PassthroughSpecializationContext Instance = new();

    private PassthroughSpecializationContext() { }

    public TSymbol? GetRemappedSymbol<TSymbol>(TSymbol originalSymbol)
        where TSymbol : Symbol
    {
        return null;
    }
}
