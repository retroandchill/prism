// @file ConstraintChecker.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Diagnostics;
using Prism.Compiler.Diagnostics;
using Prism.Diagnostics;
using Prism.Semantic.Symbols;
using Prism.Utils;
using ZLinq;

namespace Prism.Compiler.Symbols;

internal readonly record struct ConstraintDiagnosticInfo(DiagnosticInfo Diagnostic, int Index);

internal static class ConstraintChecker
{
    public static ImmutableArray<ConstraintDiagnosticInfo> CheckConstraints(FunctionSymbol function)
    {
        Debug.Assert(function.IsGeneric);
        return CheckConstraints(function.GenericParameters, function.GenericArguments);
    }

    private static ImmutableArray<ConstraintDiagnosticInfo> CheckConstraints(
        ImmutableArray<GenericParameterSymbol> parameters,
        ImmutableArray<GenericArgument> arguments
    )
    {
        Debug.Assert(parameters.Length == arguments.Length);
        ImmutableArray<ConstraintDiagnosticInfo>.Builder? builder = null;

        foreach (var (parameter, argument) in parameters.AsValueEnumerable().Zip(arguments.AsValueEnumerable()))
        {
            CheckConstraints(parameter, argument, ref builder);
        }

        return builder?.DrainToImmutable() ?? [];
    }

    private static void CheckConstraints(
        GenericParameterSymbol parameter,
        GenericArgument argument,
        ref ImmutableArray<ConstraintDiagnosticInfo>.Builder? builder
    )
    {
        if (parameter is not TypeParameterSymbol typeParam)
            return;

        var typeArg = (TypeSymbol)argument;
        CheckConstraints(typeParam, typeArg, ref builder);
    }

    private static void CheckConstraints(
        TypeParameterSymbol parameter,
        TypeSymbol argument,
        ref ImmutableArray<ConstraintDiagnosticInfo>.Builder? builder
    )
    {
        if (parameter == argument)
            return;

        if (argument is TypeParameterSymbol typeParam)
        {
            if (parameter.ConstraintTypes.All(symbol => typeParam.AllEffectiveInterfaces.Contains(symbol)))
                return;

            builder ??= ImmutableArray.CreateBuilder<ConstraintDiagnosticInfo>();
            var firstConcept = parameter.ConstraintTypes[0];
            builder.Add(
                new ConstraintDiagnosticInfo(
                    DiagnosticInfo.MustImplementConcept(
                        argument,
                        firstConcept,
                        parameter,
                        parameter.ContainingSymbol.RequireNonNull()
                    ),
                    parameter.Ordinal
                )
            );
        }
        else
        {
            if (parameter.ConstraintTypes.All(symbol => argument.AllConcepts.Contains(symbol)))
                return;
            builder ??= ImmutableArray.CreateBuilder<ConstraintDiagnosticInfo>();
            var firstConcept = parameter.ConstraintTypes[0];
            builder.Add(
                new ConstraintDiagnosticInfo(
                    DiagnosticInfo.MustImplementConcept(
                        argument,
                        firstConcept,
                        parameter,
                        parameter.ContainingSymbol.RequireNonNull()
                    ),
                    parameter.Ordinal
                )
            );
        }
    }
}
