// @file WellKnownAttributeData.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

namespace Prism.Compiler.Semantic;

internal abstract class WellKnownAttributeData;

internal sealed class FunctionWellKnownAttributeData : WellKnownAttributeData
{
    public required AbiKind Abi { get; init; }
    public required string? LinkageName { get; init; }

    public required Inlining? Inlining { get; init; }

    public required IntrinsicFunction IntrinsicKind { get; init; }

    public bool IsIntrinsic => IntrinsicKind != IntrinsicFunction.None;
}

internal sealed class PropertyWellKnownAttributeData : WellKnownAttributeData
{
    public required IntrinsicProperty IntrinsicKind { get; init; }
}
