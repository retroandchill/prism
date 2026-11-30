using System.Collections.Immutable;
using System.Diagnostics;
using Prism.Compiler.Symbols.Substituted;
using Prism.Semantic.Symbols;

namespace Prism.Compiler.Symbols.Synthesized;

internal sealed class SynthesizedTypeParameterSymbol : SubstitutedTypeParameterSymbolBase
{
    private readonly bool _propagateAttributes;

    public SynthesizedTypeParameterSymbol(
        Symbol newContainer,
        SubstitutionMap map,
        TypeParameterSymbol substitutedFrom,
        int ordinal,
        bool propagateAttributes
    )
        : base(newContainer, map, substitutedFrom, ordinal)
    {
        Debug.Assert(ContainingSymbol.OriginalDefinition != UnderlyingSymbol.ContainingSymbol?.OriginalDefinition);
        _propagateAttributes = propagateAttributes;
    }

    public override bool IsImplicitlyDeclared => true;

    protected override TypeParameterSymbol GetOriginalDefinition() => PublicSymbol;

    public override ImmutableArray<AttributeData> GetAttributes()
    {
        return _propagateAttributes ? UnderlyingSymbol.GetAttributes() : [];
    }
}
