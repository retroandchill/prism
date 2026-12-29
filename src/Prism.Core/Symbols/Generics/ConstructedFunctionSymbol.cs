using System.Collections.Immutable;
using Prism.Symbols.Substituted;
using Prism.Utils;

namespace Prism.Symbols.Generics;

internal sealed class ConstructedFunctionSymbol : SubstitutedFunctionSymbol
{
    public ConstructedFunctionSymbol(FunctionSymbol constructedFrom, ImmutableArray<GenericArgument> genericArguments)
        : base(
            constructedFrom.ContainingMemberContainer.RequireNonNull(),
            new SubstitutionMap(
                constructedFrom.ContainingMemberContainer,
                constructedFrom.GenericParameters,
                genericArguments
            ),
            constructedFrom.OriginalDefinition,
            constructedFrom,
            genericArguments: genericArguments
        )
    {
        IsConcrete = GenericArguments.All(g => g.IsConcrete);
    }

    public override bool IsConcrete { get; }
}
