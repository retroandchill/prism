// @file InferenceSubstitutionMap.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using Prism.Compiler.Symbols;
using Prism.Semantic;
using Prism.Semantic.Symbols;

namespace Prism.Compiler.Binding.Semantics.OverloadResolution;

using ConstantMapping = Dictionary<ConstantParameterSymbol, ConstantExpression>;
using TypeMapping = Dictionary<TypeParameterSymbol, TypeSymbol>;

internal sealed class InferenceSubstitutionMap : BaseSubstitutionMap
{
    public TypeMapping TypeMapping { get; } = new(ReferenceEqualityComparer.Instance);
    public ConstantMapping ConstantMapping { get; } = new(ReferenceEqualityComparer.Instance);

    protected override TypeSymbol SubstituteTypeParameter(
        TypeParameterSymbol typeSymbol,
        ISpecializationContext context
    )
    {
        // If it's not mapped we need to pass it through
        return TypeMapping.GetValueOrDefault(typeSymbol) ?? typeSymbol;
    }

    public override ConstantExpression SubstituteConstantParameter(ConstantParameterSymbol constantParameterSymbol)
    {
        return ConstantMapping.TryGetValue(constantParameterSymbol, out var constant)
            ? constant
            : base.SubstituteConstantParameter(constantParameterSymbol);
    }
}
