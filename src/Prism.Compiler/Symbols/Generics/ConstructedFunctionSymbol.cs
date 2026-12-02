using System.Collections.Immutable;
using Prism.Compiler.Symbols.Substituted;
using Prism.Semantic.Symbols;
using Prism.Utils;

namespace Prism.Compiler.Symbols.Generics;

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
            constructedFrom
        )
    {
        GenericArguments = genericArguments;
        IsConcrete = GenericArguments.All(g => g.IsConcrete);
    }

    public override bool IsConcrete { get; }
}
