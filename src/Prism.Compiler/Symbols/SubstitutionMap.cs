// @file GenericMap.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Frozen;
using Prism.Semantic;
using Prism.Semantic.Symbols;

namespace Prism.Compiler.Symbols;

internal readonly union MapOrType(SubstitutionMap, TypeSymbol);

internal sealed class SubstitutionMap : AbstractSubstitutionMap
{
    private readonly FrozenDictionary<TypeParameterSymbol, TypeSymbol> _typeMapping;
    private readonly FrozenDictionary<ConstantParameterSymbol, ConstantExpression> _constantMapping;

    public SubstitutionMap(
        FrozenDictionary<TypeParameterSymbol, TypeSymbol> typeMapping,
        FrozenDictionary<ConstantParameterSymbol, ConstantExpression> constantMapping
    )
    {
        _typeMapping = typeMapping;
        _constantMapping = constantMapping;
    }

    protected override TypeSymbol SubstituteTypeParameter(TypeParameterSymbol typeSymbol)
    {
        // If it's not mapped we need to pass it through
        return _typeMapping.GetValueOrDefault(typeSymbol) ?? typeSymbol;
    }

    public override ConstantExpression SubstituteConstantParameter(ConstantParameterSymbol constantParameterSymbol)
    {
        return _constantMapping.TryGetValue(constantParameterSymbol, out var constant)
            ? constant
            : base.SubstituteConstantParameter(constantParameterSymbol);
    }
}
