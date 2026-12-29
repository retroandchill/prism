// @file UnboundNullType.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

namespace Prism.Symbols.Intermediate;

internal sealed class UnboundNullTypeSymbol : IntermediateBindingTypeSymbol
{
    public static UnboundNullTypeSymbol Instance { get; } = new();
    public override string Name => "null";
    public override NamedTypeKind Kind => NamedTypeKind.Class;
    public override bool IsNullType => true;
}
