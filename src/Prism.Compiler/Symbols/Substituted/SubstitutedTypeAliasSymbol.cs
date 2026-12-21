// @file SubstitutedTypeAliasSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using Prism.Compiler.Symbols.Wrapped;
using Prism.Semantic;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;
using Prism.Utils;

namespace Prism.Compiler.Symbols.Substituted;

internal sealed class SubstitutedTypeAliasSymbol(
    NamedTypeSymbol containingType,
    TypeAliasSymbol originalDefinition,
    ISpecializationContext specializationContext
) : WrappedTypeAliasSymbol(originalDefinition), IEquatableSymbolData
{
    private MapOrType _mapOrType = containingType.SubstitutionMap.RequireNonNull();

    public override Symbol ContainingSymbol => ContainingType;
    public override MemberContainerSymbol ContainingMemberContainer => ContainingType;
    public override NamedTypeSymbol ContainingType { get; } = containingType;

    protected override TypeAliasSymbol GetOriginalDefinition() => UnderlyingSymbol;

    public override TypeSymbol AliasedType
    {
        get
        {
            var mapOrType = _mapOrType;
            return mapOrType switch
            {
                TypeSymbol type => type,
                SubstitutionMap map => ApplyTypeSubstitution(map),
            };
        }
    }

    private TypeSymbol ApplyTypeSubstitution(SubstitutionMap map)
    {
        var substituted = map.SubstituteType(OriginalDefinition.AliasedType, specializationContext);
        _mapOrType = substituted;
        return substituted;
    }

    public bool EqualsSymbolData(ISymbolData other, SymbolCompareKind kind)
    {
        if (ReferenceEquals(this, other))
            return true;

        return other is SubstitutedParameterSymbol otherParam
            && OriginalDefinition.Equals(other.PublicSymbol, kind)
            && ContainingSymbol.Equals(otherParam.ContainingSymbol, kind);
    }

    public int GetHashCode(SymbolCompareKind kind)
    {
        return HashCode.Combine(ContainingSymbol.GetHashCode(kind), OriginalDefinition.GetHashCode(kind));
    }
}
