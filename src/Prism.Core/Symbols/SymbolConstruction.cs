using System.Collections.Immutable;
using Prism.Symbols.Generics;
using ZLinq;
using ConstantValue = Prism.Semantic.Constants.ConstantValue;

namespace Prism.Symbols;

internal static class SymbolConstruction
{
    public static void ThrowIfArgTypesMismatch(
        ImmutableArray<GenericParameterSymbol> parameters,
        ImmutableArray<GenericArgument> arguments
    )
    {
        foreach (var (parameter, argument) in parameters.AsValueEnumerable().Zip(arguments.AsValueEnumerable()))
        {
            switch (parameter)
            {
                case TypeParameterSymbol:
                    if (argument is not TypeSymbol)
                        throw new InvalidOperationException();
                    break;
                case ConstantParameterSymbol:
                    if (argument is not ConstantValue and not IUnevaluatedExpression)
                        throw new InvalidOperationException();
                    break;
            }
        }
    }

    public static bool GenericParametersMatchGenericArguments(
        ImmutableArray<GenericParameterSymbol> parameters,
        ImmutableArray<GenericArgument> arguments
    )
    {
        foreach (var (parameter, argument) in parameters.AsValueEnumerable().Zip(arguments.AsValueEnumerable()))
        {
            if (parameter != argument)
                return false;
        }

        return true;
    }
}
