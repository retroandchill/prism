// @file GenericMap.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Prism.Compiler.Symbols.Substituted;
using Prism.Compiler.Symbols.Synthesized;
using Prism.Semantic;
using Prism.Semantic.Symbols;
using ZLinq;

namespace Prism.Compiler.Symbols;

using ConstantMapping = Dictionary<ConstantParameterSymbol, ConstantExpression>;
using TypeMapping = Dictionary<TypeParameterSymbol, TypeSymbol>;

internal readonly union MapOrType(SubstitutionMap, TypeSymbol);

internal abstract class BaseSubstitutionMap : AbstractSubstitutionMap
{
    protected sealed override NamedTypeSymbol CreateSubstitutedType(
        NamedTypeSymbol target,
        NamedTypeSymbol containingType,
        ISpecializationContext context
    )
    {
        return target.OriginalDefinition.Substitute(containingType, context);
    }
}

internal sealed class SubstitutionMap : BaseSubstitutionMap
{
    private readonly TypeMapping _typeMapping;
    private readonly ConstantMapping _constantMapping;

    public SubstitutionMap(
        MemberContainerSymbol containingMemberContainer,
        ImmutableArray<GenericParameterSymbol> genericParameters,
        ImmutableArray<GenericArgument> typeArguments
    )
        : this(ForMemberContainer(containingMemberContainer))
    {
        Debug.Assert(genericParameters.Length == typeArguments.Length);
        foreach (var (param, arg) in genericParameters.AsValueEnumerable().Zip(typeArguments.AsValueEnumerable()))
        {
            switch (param)
            {
                case TypeParameterSymbol typeParam:
                {
                    var asType = (TypeSymbol)arg;
                    if (asType != typeParam)
                    {
                        _typeMapping.Add(typeParam, (TypeSymbol)arg);
                    }
                    break;
                }
                case ConstantParameterSymbol constantParam:
                {
                    var expression = (ConstantExpression)arg;
                    if (expression != constantParam)
                    {
                        _constantMapping.Add(constantParam, (ConstantExpression)arg);
                    }

                    break;
                }
            }
        }
    }

    private static (TypeMapping, ConstantMapping) ForMemberContainer(MemberContainerSymbol memberContainer)
    {
        if (memberContainer.Data is not SubstitutedNamedTypeSymbol substitutedNamedType)
        {
            return (
                new TypeMapping(ReferenceEqualityComparer.Instance),
                new ConstantMapping(ReferenceEqualityComparer.Instance)
            );
        }

        return (
            new TypeMapping(substitutedNamedType.SubstitutionMap._typeMapping, ReferenceEqualityComparer.Instance),
            new ConstantMapping(
                substitutedNamedType.SubstitutionMap._constantMapping,
                ReferenceEqualityComparer.Instance
            )
        );
    }

    private SubstitutionMap((TypeMapping Types, ConstantMapping Constants) mappings)
        : this(mappings.Types, mappings.Constants) { }

    private SubstitutionMap(TypeMapping typeMapping, ConstantMapping constantMapping)
    {
        _typeMapping = typeMapping.ToDictionary(ReferenceEqualityComparer.Instance);
        _constantMapping = constantMapping.ToDictionary(ReferenceEqualityComparer.Instance);
    }

    protected override TypeSymbol SubstituteTypeParameter(
        TypeParameterSymbol typeSymbol,
        ISpecializationContext context
    )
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

    public (SubstitutionMap, ImmutableArray<GenericParameterSymbol>) WithAlphaRename(
        ImmutableArray<GenericParameterSymbol> oldGenericParameters,
        Symbol newOwner,
        bool propagateAttributes,
        ISpecializationContext specializationContext
    )
    {
        if (oldGenericParameters.Length == 0)
        {
            return (this, []);
        }

        var result = new SubstitutionMap(_typeMapping, _constantMapping);

        var newGenericParameters = new GenericParameterSymbol[oldGenericParameters.Length];
        var synthesized = !ReferenceEquals(
            oldGenericParameters[0].ContainingSymbol?.OriginalDefinition,
            newOwner.OriginalDefinition
        );

        foreach (var (ordinal, parameter) in oldGenericParameters.AsValueEnumerable().Index())
        {
            switch (parameter)
            {
                case TypeParameterSymbol typeParam:
                {
                    var newParam = synthesized
                        ? new SynthesizedTypeParameterSymbol(
                            newOwner,
                            result,
                            typeParam,
                            ordinal,
                            propagateAttributes
                        ).PublicSymbol
                        : new SubstitutedTypeParameterSymbol(newOwner, result, typeParam, ordinal).PublicSymbol;
                    result._typeMapping.Add(typeParam, newParam);
                    newGenericParameters[ordinal] = newParam;
                    break;
                }
                case ConstantParameterSymbol constantParam:
                {
                    var newParam = synthesized
                        ? new SynthesizedConstantParameterSymbol(
                            newOwner,
                            result,
                            constantParam,
                            ordinal,
                            propagateAttributes,
                            specializationContext
                        ).PublicSymbol
                        : new SubstitutedConstantParameterSymbol(
                            newOwner,
                            result,
                            constantParam,
                            ordinal,
                            specializationContext
                        ).PublicSymbol;
                    result._constantMapping.Add(constantParam, newParam);
                    newGenericParameters[ordinal] = newParam;
                    break;
                }
            }
        }

        return (result, ImmutableCollectionsMarshal.AsImmutableArray(newGenericParameters));
    }

    internal (SubstitutionMap, ImmutableArray<GenericParameterSymbol>) WithAlphaRename(
        FunctionSymbol oldOwner,
        FunctionSymbol newOwner,
        bool propagateAttributes,
        ISpecializationContext specializationContext
    )
    {
        Debug.Assert(oldOwner.ConstructedFrom == oldOwner);
        return WithAlphaRename(
            oldOwner.OriginalDefinition.GenericParameters,
            newOwner,
            propagateAttributes,
            specializationContext
        );
    }

    internal (SubstitutionMap, ImmutableArray<GenericParameterSymbol>) WithAlphaRename(
        NamedTypeSymbol oldOwner,
        NamedTypeSymbol newOwner,
        bool propagateAttributes,
        ISpecializationContext specializationContext
    )
    {
        Debug.Assert(oldOwner.ConstructedFrom == oldOwner);
        return WithAlphaRename(
            oldOwner.OriginalDefinition.GenericParameters,
            newOwner,
            propagateAttributes,
            specializationContext
        );
    }
}
