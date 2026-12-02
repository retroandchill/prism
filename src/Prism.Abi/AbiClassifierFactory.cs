// @file AbiClassifierFactory.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

namespace Prism.Abi;

internal static class AbiClassifierFactory
{
    public static IAbiClassifier Get(AbiKind kind)
    {
        return kind switch
        {
            // TODO: Actually add platform-aware C-linkage detection
            AbiKind.Internal or AbiKind.C => InternalAbiClassifier.Instance,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
        };
    }
}
