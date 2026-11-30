using System.Diagnostics;
using Prism.Compiler.Symbols.Wrapped;
using Prism.Semantic.Symbols;

namespace Prism.Compiler.Symbols.Substituted;

internal abstract class SubstitutedConstantParameterSymbolBase : WrappedConstantParameterSymbol
{
    private MapOrType _mapOrType;

    internal SubstitutedConstantParameterSymbolBase(
        Symbol newContainer,
        SubstitutionMap map,
        ConstantParameterSymbol substitutedFrom,
        int ordinal
    )
        : base(substitutedFrom)
    {
        ContainingSymbol = newContainer;
        _mapOrType = map;
        Ordinal = ordinal;
    }

    public override Symbol ContainingSymbol { get; }

    public override int Ordinal { get; }

    public override TypeSymbol Type
    {
        get
        {
            var mapOrType = _mapOrType;
            return mapOrType switch
            {
                TypeSymbol type => type,
                SubstitutionMap map => ApplyTypeSubstitution(map),
            };
        }
    }

    private TypeSymbol ApplyTypeSubstitution(SubstitutionMap map)
    {
        var substituted = map.SubstituteType(OriginalDefinition.Type);
        _mapOrType = substituted;
        return substituted;
    }

    public override Compilation? DeclaringCompilation => ContainingSymbol.DeclaringCompilation;
}

internal sealed class SubstitutedConstantParameterSymbol : SubstitutedConstantParameterSymbolBase
{
    public SubstitutedConstantParameterSymbol(
        Symbol newContainer,
        SubstitutionMap map,
        ConstantParameterSymbol substitutedFrom,
        int ordinal
    )
        : base(newContainer, map, substitutedFrom, ordinal)
    {
        Debug.Assert(ContainingSymbol.OriginalDefinition == UnderlyingSymbol.ContainingSymbol?.OriginalDefinition);
    }

    protected override ConstantParameterSymbol GetOriginalDefinition()
    {
        return UnderlyingSymbol.OriginalDefinition;
    }
}
