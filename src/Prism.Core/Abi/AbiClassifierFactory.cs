// @file AbiClassifierFactory.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using Prism.Abi.Platform;
using Prism.Configuration;

namespace Prism.Abi;

internal static class AbiClassifierFactory
{
    public static IAbiClassifier Get(AbiKind kind, TargetInfo targetInfo)
    {
        return kind switch
        {
            // TODO: Actually add platform-aware C-linkage detection
            AbiKind.Internal => targetInfo.PointerWidth switch
            {
                PointerWidth.X32 => InternalAbiClassifier.X32,
                PointerWidth.X64 => InternalAbiClassifier.X64,
                _ => throw new InvalidOperationException("Invalid pointer width"),
            },
            AbiKind.C => GetCClassifier(targetInfo),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
        };
    }

    private static IAbiClassifier GetCClassifier(TargetInfo targetInfo)
    {
        return (targetInfo.Architecture, targetInfo.OperatingSystem) switch
        {
            (TargetArchitecture.X64, TargetOperatingSystem.Windows) => MsvcX64AbiClassifier.Instance,
            _ => throw new InvalidOperationException("Unsupported ABI"),
        };
    }
}
