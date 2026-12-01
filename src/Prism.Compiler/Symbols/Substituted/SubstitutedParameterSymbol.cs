// @file SubstitutedParameterSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using Prism.Compiler.Symbols.Wrapped;
using Prism.Semantic;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;

namespace Prism.Compiler.Symbols.Substituted;

internal sealed class SubstitutedParameterSymbol(
    FunctionSymbol function,
    SubstitutionMap mapOrType,
    ParameterSymbol originalDefinition,
    ISpecializationContext specializationContext
) : WrappedParameterSymbol(originalDefinition), IEquatableSymbolData
{
    private MapOrType _mapOrType = mapOrType;

    public override Symbol ContainingSymbol { get; } = function;

    public override FunctionSymbol? ContainingFunction => ContainingSymbol as FunctionSymbol;

    protected override ParameterSymbol GetOriginalDefinition() => UnderlyingSymbol;

    public override TypeSymbol Type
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
        var substituted = map.SubstituteType(OriginalDefinition.Type, specializationContext);
        _mapOrType = substituted;
        return substituted;
    }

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
