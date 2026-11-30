// @file UnboundNullType.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using Prism.Semantic.Symbols.Data;

namespace Prism.BoundTree.Symbols.Intermediate;

internal sealed class UnboundNullTypeSymbol : IntermediateBindingTypeSymbol, ITypeSymbolData
{
    public static UnboundNullTypeSymbol Instance { get; } = new();
    public override string Name => "null";
    public override NamedTypeKind Kind => NamedTypeKind.Class;
    public bool IsNullType => true;
}
