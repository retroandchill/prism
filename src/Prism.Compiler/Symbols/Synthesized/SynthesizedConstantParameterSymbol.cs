using System.Collections.Immutable;
using System.Diagnostics;
using Prism.Compiler.Symbols.Substituted;
using Prism.Semantic;
using Prism.Semantic.Symbols;

namespace Prism.Compiler.Symbols.Synthesized;

internal sealed class SynthesizedConstantParameterSymbol : SubstitutedConstantParameterSymbolBase
{
    private readonly bool _propagateAttributes;

    public SynthesizedConstantParameterSymbol(
        Symbol newContainer,
        SubstitutionMap map,
        ConstantParameterSymbol substitutedFrom,
        int ordinal,
        bool propagateAttributes,
        ISpecializationContext specializationContext
    )
        : base(newContainer, map, substitutedFrom, ordinal, specializationContext)
    {
        Debug.Assert(ContainingSymbol.OriginalDefinition != UnderlyingSymbol.ContainingSymbol?.OriginalDefinition);
        _propagateAttributes = propagateAttributes;
    }

    public override bool IsImplicitlyDeclared => true;

    protected override ConstantParameterSymbol GetOriginalDefinition() => PublicSymbol;

    public override ImmutableArray<AttributeData> GetAttributes()
    {
        return _propagateAttributes ? UnderlyingSymbol.GetAttributes() : [];
    }
}
