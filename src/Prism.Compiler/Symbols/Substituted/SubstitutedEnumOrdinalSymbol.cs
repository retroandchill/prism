// @file SubstitutedEnumOrdinal.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using Prism.Compiler.Symbols.Wrapped;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;

namespace Prism.Compiler.Symbols.Substituted;

internal sealed class SubstitutedEnumOrdinalSymbol(NamedTypeSymbol containingType, EnumOrdinalSymbol originalDefinition)
    : WrappedEnumOrdinalSymbol(originalDefinition),
        IEquatableSymbolData
{
    public override Symbol ContainingSymbol => ContainingType;
    public override MemberContainerSymbol ContainingMemberContainer => ContainingType;
    public override NamedTypeSymbol ContainingType { get; } = containingType;

    public override TypeSymbol Type => ContainingType;

    protected override EnumOrdinalSymbol GetOriginalDefinition() => UnderlyingSymbol;

    public bool EqualsSymbolData(ISymbolData other, SymbolCompareKind kind)
    {
        if (ReferenceEquals(this, other))
            return true;

        return other is SubstitutedParameterSymbol otherParam
            && Ordinal == otherParam.Ordinal
            && ContainingSymbol.Equals(otherParam.ContainingSymbol, kind);
    }

    public int GetHashCode(SymbolCompareKind kind)
    {
        return HashCode.Combine(ContainingSymbol.GetHashCode(kind), OriginalDefinition.Ordinal);
    }
}
