// @file MsvcX64AbiClassifier.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Runtime.InteropServices;
using Prism.Semantic.Symbols;
using ZLinq;

namespace Prism.Abi.Platform;

internal sealed class MsvcX64AbiClassifier : IAbiClassifier
{
    private MsvcX64AbiClassifier() { }

    public static readonly MsvcX64AbiClassifier Instance = new();

    public FunctionAbi Classify(FunctionSymbol function)
    {
        var returnTypeClassification = function.ReturnsVoid
            ? AbiValueClassification.Ignore
            : ClassifyType(function.ReturnType);

        AbiValueClassification? receiver = function.ReceiverType is not null
            ? ClassifyType(function.ReceiverType)
            : null;

        var parameterClassifications = new ParameterAbi[function.Parameters.Length];
        foreach (var (i, parameter) in function.Parameters.AsValueEnumerable().Index())
        {
            parameterClassifications[i] = new ParameterAbi(parameter, ClassifyType(parameter.Type));
        }

        return new FunctionAbi(
            function,
            receiver,
            ImmutableCollectionsMarshal.AsImmutableArray(parameterClassifications),
            new ReturnAbi(function.ReturnType, returnTypeClassification)
        );
    }

    private static AbiValueClassification ClassifyType(TypeSymbol type)
    {
        if (type is ArrayTypeSymbol)
            return AbiValueClassification.Indirect;

        var layout = type.GetLayout();
        if (layout.Size == 0)
        {
            // The C-standard does not allow zero-sized types, but we need to handle them anyway.
            return AbiValueClassification.Ignore;
        }

        if (!IsWin64DirectAggregateSize(layout.Size))
            return AbiValueClassification.Indirect;

        if (type.SpecialType.IsNumeric || type.SpecialType.IsCharacter)
            return AbiValueClassification.Direct;

        return AbiValueClassification.CoerceToSingleRegister;
    }

    private static bool IsWin64DirectAggregateSize(ulong size)
    {
        return size is 1 or 2 or 4 or 8;
    }
}
