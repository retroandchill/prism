// @file LocalClassifier.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Frozen;
using Prism.Abi;
using Prism.Configuration;
using Prism.Semantic.Symbols;
using Singulink.Enums;

namespace Prism.Mir.Analysis;

public enum LocalStorageKind : byte
{
    SsaRegister,
    StackSlot,
    IndirectParameter,
}

public readonly record struct LocalClassification
{
    public LocalStorageKind StorageKind { get; private init; }

    public bool IsStoredInMemory => StorageKind is LocalStorageKind.StackSlot or LocalStorageKind.IndirectParameter;

    public static FrozenDictionary<Local, LocalClassification> GetClassifications<T>(
        T compilation,
        Function mirFunction,
        CancellationToken cancellationToken
    )
        where T : class, IAbiLookup
    {
        var localFlow = FunctionAnalyzer.AnalyzeLocalFlow(mirFunction, compilation, cancellationToken);

        var abi = compilation.GetFunctionAbi(mirFunction.Symbol);
        var pointerWidth = compilation.PointerWidth;
        return localFlow.ToFrozenDictionary(
            pair => pair.Key,
            pair => ClassifyLocal(pair.Key, pair.Value, abi, pointerWidth, cancellationToken)
        );
    }

    private static LocalClassification ClassifyLocal(
        Local local,
        LocalUsageInfo info,
        FunctionAbi abi,
        PointerWidth pointerWidth,
        CancellationToken cancellationToken
    )
    {
        var abiClassification = GetClassification();
        switch (abiClassification)
        {
            case AbiValueClassification.Indirect:
                return new LocalClassification { StorageKind = LocalStorageKind.IndirectParameter };
            case AbiValueClassification.CoerceToSingleRegister or AbiValueClassification.CoerceToTwoRegisters:
                return new LocalClassification { StorageKind = LocalStorageKind.StackSlot };
        }

        if (local.Type is ArrayTypeSymbol)
        {
            return new LocalClassification { StorageKind = LocalStorageKind.StackSlot };
        }

        var layout = local.Type.GetLayout(cancellationToken);
        if (
            layout.Size > 2 * (uint)pointerWidth.Size
            || info.IsAddressed
            || info.WriteCount > 1
            || info.Projection.HasAnyFlag(ProjectionUsage.ReadWrite)
        )
        {
            return new LocalClassification { StorageKind = LocalStorageKind.StackSlot };
        }

        return new LocalClassification { StorageKind = LocalStorageKind.SsaRegister };

        AbiValueClassification? GetClassification()
        {
            if (local.Id == LocalId.ReturnSlot)
                return abi.Return.Classification;

            if (local.Id == LocalId.ThisSlot && abi.Receiver is not null)
                return abi.Receiver;

            if (local.AssociatedSymbol is ParameterSymbol p)
            {
                return abi.GetParameterClassification(p);
            }

            return null;
        }
    }
}
