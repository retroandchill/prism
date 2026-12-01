using System.Diagnostics;
using Prism.Compiler.Symbols.Wrapped;
using Prism.Semantic;
using Prism.Semantic.Symbols;

namespace Prism.Compiler.Symbols.Substituted;

internal abstract class SubstitutedConstantParameterSymbolBase : WrappedConstantParameterSymbol
{
    private MapOrType _mapOrType;
    private readonly ISpecializationContext _specializationContext;

    internal SubstitutedConstantParameterSymbolBase(
        Symbol newContainer,
        SubstitutionMap map,
        ConstantParameterSymbol substitutedFrom,
        int ordinal,
        ISpecializationContext specializationContext
    )
        : base(substitutedFrom)
    {
        ContainingSymbol = newContainer;
        _mapOrType = map;
        Ordinal = ordinal;
        _specializationContext = specializationContext;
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
        var substituted = map.SubstituteType(OriginalDefinition.Type, _specializationContext);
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
        int ordinal,
        ISpecializationContext specializationContext
    )
        : base(newContainer, map, substitutedFrom, ordinal, specializationContext)
    {
        Debug.Assert(ContainingSymbol.OriginalDefinition == UnderlyingSymbol.ContainingSymbol?.OriginalDefinition);
    }

    protected override ConstantParameterSymbol GetOriginalDefinition()
    {
        return UnderlyingSymbol.OriginalDefinition;
    }
}
