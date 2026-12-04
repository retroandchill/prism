// @file InternalAbiClassifier.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.InteropServices;
using Prism.Configuration;
using Prism.Semantic.Layout;
using Prism.Semantic.Symbols;
using ZLinq;

namespace Prism.Abi;

internal sealed class InternalAbiClassifier : IAbiClassifier
{
    private InternalAbiClassifier() { }

    public static InternalAbiClassifier Instance { get; } = new();

    public FunctionAbi Classify(FunctionSymbol function, TargetInfo targetInfo)
    {
        var returnTypeClassification = function.ReturnsVoid
            ? AbiValueClassification.Ignore
            : ClassifyType(function.ReturnType, targetInfo.PointerWidth);

        AbiValueClassification? receiver = function.ReceiverType is not null
            ? ClassifyType(function.ReceiverType, targetInfo.PointerWidth)
            : null;

        var parameterClassifications = new ParameterAbi[function.Parameters.Length];
        foreach (var (i, parameter) in function.Parameters.AsValueEnumerable().Index())
        {
            parameterClassifications[i] = new ParameterAbi(
                parameter,
                ClassifyType(parameter.Type, targetInfo.PointerWidth)
            );
        }

        return new FunctionAbi(
            function,
            receiver,
            ImmutableCollectionsMarshal.AsImmutableArray(parameterClassifications),
            new ReturnAbi(function.ReturnType, returnTypeClassification)
        );
    }

    private static AbiValueClassification ClassifyType(TypeSymbol type, PointerWidth pointerWidth)
    {
        var layout = type.GetLayout();
        return ClassifyType(layout, pointerWidth);
    }

    private static AbiValueClassification ClassifyType(TypeLayout layout, PointerWidth pointerWidth)
    {
        return layout switch
        {
            EmptyLayout => AbiValueClassification.Ignore,
            ScalarLayout => AbiValueClassification.Direct,
            StructLayout structLayout => ClassifyType(structLayout, pointerWidth),
            ArrayLayout => AbiValueClassification.Indirect,
            TaggedNullableLayout tagged => ClassifyType(tagged.StructRepresentation, pointerWidth),
            OptimizedNullableLayout optimized => ClassifyType(optimized.UnderlyingLayout, pointerWidth),
        };
    }

    private static AbiValueClassification ClassifyType(StructLayout layout, PointerWidth pointerWidth)
    {
        Debug.Assert(layout.Fields.Length >= 2);

        if (layout.Fields.Length > 2 || layout.Size > (ushort)(2 * pointerWidth.Size))
        {
            return AbiValueClassification.Indirect;
        }

        var classification1 = ClassifyType(layout.Fields[0].Type, pointerWidth);
        var classification2 = ClassifyType(layout.Fields[1].Type, pointerWidth);

        if (classification1 == AbiValueClassification.Direct && classification2 == AbiValueClassification.Direct)
        {
            return AbiValueClassification.Direct;
        }

        return AbiValueClassification.Indirect;
    }
}
