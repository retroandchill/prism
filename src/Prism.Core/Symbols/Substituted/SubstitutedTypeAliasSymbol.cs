// @file SubstitutedTypeAliasSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using Prism.Semantic;
using Prism.Symbols.Wrapped;
using Prism.Utils;

namespace Prism.Symbols.Substituted;

internal sealed class SubstitutedTypeAliasSymbol(
    NamedTypeSymbol containingType,
    TypeAliasSymbol originalDefinition,
    ISpecializationContext specializationContext
) : WrappedTypeAliasSymbol(originalDefinition)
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

    protected override bool EqualsCore(TypeSymbol other, SymbolCompareKind kind)
    {
        return other is SubstitutedTypeParameterSymbol otherParam
            && OriginalDefinition.Equals(other, kind)
            && ContainingSymbol.Equals(otherParam.ContainingSymbol, kind);
    }

    public override int GetHashCode(SymbolCompareKind kind)
    {
        return HashCode.Combine(ContainingSymbol.GetHashCode(kind), OriginalDefinition.GetHashCode(kind));
    }
}
