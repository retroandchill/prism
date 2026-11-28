// @file ConstantParameterDefinition.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

namespace Prism.Metadata.Symbols;

public sealed class ConstantParameterDefinition : GenericParameterDefinition
{
    public new ConstantParameterHandle Handle { get; }

    protected override GenericParameterHandle GetHandle() => Handle;
}
