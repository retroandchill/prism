using System.Collections.Immutable;
using Prism.Compiler.Symbols.Generics;
using Prism.Constants;
using Prism.Semantic.Symbols;
using ZLinq;

namespace Prism.Compiler.Symbols;

public static class SymbolConstruction
{
    public static NamedTypeSymbol Construct(NamedTypeSymbol symbol, params ImmutableArray<GenericArgument> arguments)
    {
        if (!ReferenceEquals(symbol, symbol.ConstructedFrom) || !symbol.IsGeneric)
            throw new InvalidOperationException();

        var parameters = symbol.GenericParameters;
        ArgumentOutOfRangeException.ThrowIfNotEqual(parameters.Length, arguments.Length, nameof(arguments));

        if (GenericParametersMatchGenericArguments(parameters, arguments))
            return symbol;

        ThrowIfArgTypesMismatch(parameters, arguments);
        return new ConstructedNamedTypeSymbol(symbol, arguments).PublicSymbol;
    }

    public static FunctionSymbol Construct(FunctionSymbol symbol, params ImmutableArray<GenericArgument> arguments)
    {
        if (!ReferenceEquals(symbol, symbol.ConstructedFrom) || !symbol.IsGeneric)
            throw new InvalidOperationException();

        var parameters = symbol.GenericParameters;
        ArgumentOutOfRangeException.ThrowIfNotEqual(parameters.Length, arguments.Length, nameof(arguments));

        if (GenericParametersMatchGenericArguments(parameters, arguments))
            return symbol;

        ThrowIfArgTypesMismatch(parameters, arguments);
        return new ConstructedFunctionSymbol(symbol, arguments).PublicSymbol;
    }

    private static void ThrowIfArgTypesMismatch(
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

    private static bool GenericParametersMatchGenericArguments(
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
