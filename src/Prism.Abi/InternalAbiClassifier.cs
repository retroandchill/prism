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
    private readonly ulong _maxAggregateSize;

    private InternalAbiClassifier(PointerWidth pointerWidth)
    {
        _maxAggregateSize = 2 * (uint)pointerWidth.Size;
    }

    public static InternalAbiClassifier X32 { get; } = new(PointerWidth.X32);

    public static InternalAbiClassifier X64 { get; } = new(PointerWidth.X64);

    public FunctionAbi Classify(FunctionSymbol function)
    {
        var returnTypeClassification = function.ReturnsVoid
            ? AbiValueClassification.Ignore
            : ClassifyType(function.ReturnType);

        AbiValueClassification? receiver = function.LoweredReceiverType is not null
            ? ClassifyType(function.LoweredReceiverType)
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

    private AbiValueClassification ClassifyType(TypeSymbol type)
    {
        var layout = type.GetLayout();
        return ClassifyType(layout);
    }

    private AbiValueClassification ClassifyType(TypeLayout layout)
    {
        return layout switch
        {
            EmptyLayout => AbiValueClassification.Ignore,
            ScalarLayout => AbiValueClassification.Direct,
            StructLayout structLayout => ClassifyType(structLayout),
            ArrayLayout => AbiValueClassification.Indirect,
            TaggedNullableLayout tagged => ClassifyType(tagged.StructRepresentation),
            OptimizedNullableLayout optimized => ClassifyType(optimized.UnderlyingLayout),
        };
    }

    private AbiValueClassification ClassifyType(StructLayout layout)
    {
        Debug.Assert(layout.Fields.Length >= 2);

        if (layout.Fields.Length > 2 || layout.Size > _maxAggregateSize)
        {
            return AbiValueClassification.Indirect;
        }

        var classification1 = ClassifyType(layout.Fields[0].Type);
        var classification2 = ClassifyType(layout.Fields[1].Type);

        if (classification1 == AbiValueClassification.Direct && classification2 == AbiValueClassification.Direct)
        {
            return AbiValueClassification.Direct;
        }

        return AbiValueClassification.Indirect;
    }
}
