// @file GenericMap.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Frozen;
using Prism.Constants;
using Prism.Semantic.Symbols;

namespace Prism.Compiler.Symbols;

internal readonly union MapOrType(SubstitutionMap, TypeSymbol);

internal sealed class SubstitutionMap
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

    public TypeSymbol SubstituteType(TypeSymbol typeSymbol)
    {
        return typeSymbol switch
        {
            NamedTypeSymbol or TypeAliasSymbol => typeSymbol,
            TypeParameterSymbol param => SubstituteType(param),
            ArrayTypeSymbol array => SubstituteType(array),
            NullableTypeSymbol nullable => SubstituteType(nullable),
            ReferenceTypeSymbol reference => SubstituteType(reference),
        };
    }

    private TypeSymbol SubstituteType(TypeParameterSymbol typeSymbol)
    {
        // If it's not mapped we need to pass it through
        return _typeMapping.GetValueOrDefault(typeSymbol) ?? typeSymbol;
    }

    private ArrayTypeSymbol SubstituteType(ArrayTypeSymbol typeSymbol)
    {
        var oldElementType = typeSymbol.ElementType;
        var elementType = SubstituteType(oldElementType);
        var oldSize = typeSymbol.Size;
        var size = SubstituteArraySize(oldSize);

        if (ReferenceEquals(oldElementType, elementType) && size.SameAs(oldSize))
        {
            return typeSymbol;
        }

        return new ArrayTypeSymbol(elementType, size);
    }

    private ReferenceTypeSymbol SubstituteType(ReferenceTypeSymbol referenceTypeSymbol)
    {
        var oldReferencedType = referenceTypeSymbol.ReferencedType;
        var referencedType = SubstituteType(oldReferencedType);
        return ReferenceEquals(referencedType, oldReferencedType)
            ? referenceTypeSymbol
            : new ReferenceTypeSymbol(referencedType, referenceTypeSymbol.IsMutable, referenceTypeSymbol.PointerWidth);
    }

    private NullableTypeSymbol SubstituteType(NullableTypeSymbol nullableTypeSymbol)
    {
        var oldElementType = nullableTypeSymbol.ElementType;
        var elementType = SubstituteType(oldElementType);
        return ReferenceEquals(elementType, oldElementType) ? nullableTypeSymbol : new NullableTypeSymbol(elementType);
    }

    private ArraySize SubstituteArraySize(ArraySize arraySize)
    {
        if (arraySize is ConstantParameterSymbol constParam)
        {
            return SubstituteConstant(constParam) switch
            {
                IUnevaluatedExpression expression => expression,
                ConstantValue value => value switch
                {
                    IntegerConstant i => i switch
                    {
                        byte b => b,
                        ushort s => s,
                        uint u => u,
                        ulong l => l,
                        _ => throw new InvalidOperationException(
                            "We should have caught a type mismatch before this point"
                        ),
                    },
                    _ => throw new InvalidOperationException("We should have caught a type mismatch before this point"),
                },
            };
        }

        return arraySize;
    }

    public ConstantExpression SubstituteConstant(ConstantParameterSymbol constantParameterSymbol)
    {
        if (_constantMapping.TryGetValue(constantParameterSymbol, out var expr))
        {
            return expr;
        }

        return constantParameterSymbol;
    }
}
