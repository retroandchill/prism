// @file GenericParameterDefinition.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Prism.Metadata.Symbols;

public closed class GenericParameterDefinition : IAttributeHolderDefinition
{
    public GenericParameterHandle Handle => GetHandle();

    protected abstract GenericParameterHandle GetHandle();

    public ImmutableArray<CustomAttributeDefinition> CustomAttributes { get; }
}
