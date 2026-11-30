using System.Diagnostics;
using Prism.Compiler.Symbols.Wrapped;
using Prism.Semantic.Symbols;

namespace Prism.Compiler.Symbols.Substituted;

internal abstract class SubstitutedTypeParameterSymbolBase : WrappedTypeParameterSymbol
{
    private readonly SubstitutionMap _map;

    internal SubstitutedTypeParameterSymbolBase(
        Symbol newContainer,
        SubstitutionMap map,
        TypeParameterSymbol substitutedFrom,
        int ordinal
    )
        : base(substitutedFrom)
    {
        ContainingSymbol = newContainer;
        _map = map;
        Ordinal = ordinal;
    }

    public override Symbol ContainingSymbol { get; }

    public override int Ordinal { get; }

    public override Compilation? DeclaringCompilation => ContainingSymbol.DeclaringCompilation;
}

internal sealed class SubstitutedTypeParameterSymbol : SubstitutedTypeParameterSymbolBase
{
    public SubstitutedTypeParameterSymbol(
        Symbol newContainer,
        SubstitutionMap map,
        TypeParameterSymbol substitutedFrom,
        int ordinal
    )
        : base(newContainer, map, substitutedFrom, ordinal)
    {
        Debug.Assert(ContainingSymbol.OriginalDefinition == UnderlyingSymbol.ContainingSymbol?.OriginalDefinition);
    }

    protected override TypeParameterSymbol GetOriginalDefinition()
    {
        return UnderlyingSymbol.OriginalDefinition;
    }
}
