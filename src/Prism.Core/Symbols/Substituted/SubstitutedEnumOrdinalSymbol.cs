// @file SubstitutedEnumOrdinal.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using Prism.Symbols.Wrapped;

namespace Prism.Symbols.Substituted;

internal sealed class SubstitutedEnumOrdinalSymbol(NamedTypeSymbol containingType, EnumOrdinalSymbol originalDefinition)
    : WrappedEnumOrdinalSymbol(originalDefinition)
{
    public override Symbol ContainingSymbol => ContainingType;
    public override MemberContainerSymbol ContainingMemberContainer => ContainingType;
    public override NamedTypeSymbol ContainingType { get; } = containingType;

    public override TypeSymbol Type => ContainingType;

    protected override EnumOrdinalSymbol GetOriginalDefinition() => UnderlyingSymbol;

    protected override bool EqualsCore(Symbol other, SymbolCompareKind kind)
    {
        return other is SubstitutedParameterSymbol otherParam
            && Ordinal == otherParam.Ordinal
            && ContainingSymbol.Equals(otherParam.ContainingSymbol, kind);
    }

    public override int GetHashCode(SymbolCompareKind kind)
    {
        return HashCode.Combine(ContainingSymbol.GetHashCode(kind), OriginalDefinition.Ordinal);
    }
}
