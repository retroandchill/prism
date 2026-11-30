using System.Collections.Immutable;
using Prism.Constants;
using Prism.Semantic.Symbols;

namespace Prism.Semantic;

internal abstract class AbstractSubstitutionMap
{
    public TypeSymbol SubstituteType(TypeSymbol typeSymbol)
    {
        return typeSymbol switch
        {
            NamedTypeSymbol s => SubstituteNamedType(s),
            TypeAliasSymbol s => SubstituteTypeAlias(s),
            TypeParameterSymbol s => SubstituteTypeParameter(s),
            ArrayTypeSymbol s => SubstituteArrayType(s),
            NullableTypeSymbol s => SubstituteNullableType(s),
            ReferenceTypeSymbol s => SubstituteReferenceType(s),
        };
    }

    public ImmutableArray<GenericParameterSymbol> SubstituteGenericParameters(
        ImmutableArray<GenericParameterSymbol> genericParameters
    )
    {
        return genericParameters.Select(SubstituteGenericParameter).ToImmutableArray();
    }

    private GenericParameterSymbol SubstituteGenericParameter(GenericParameterSymbol genericParameterSymbol)
    {
        // Note, these casts are safe because the only places these get used are contexts where we know we mapped
        // to a type parameter or constant parameter.
        return genericParameterSymbol switch
        {
            TypeParameterSymbol s => (TypeParameterSymbol)SubstituteTypeParameter(s),
            ConstantParameterSymbol c => (ConstantParameterSymbol)SubstituteConstantParameter(c),
        };
    }

    public ConstantExpression SubstituteConstant(ConstantExpression constantExpression)
    {
        return constantExpression switch
        {
            // If we return the original constant expression instead of the underlying value we avoid unboxing
            // a value only to box it again.
            ConstantValue => constantExpression,
            IUnevaluatedExpression e => e.Substitute(this),
        };
    }

    protected virtual TypeSymbol SubstituteNamedType(NamedTypeSymbol typeSymbol) => typeSymbol;

    protected virtual TypeSymbol SubstituteTypeAlias(TypeAliasSymbol typeSymbol) => typeSymbol;

    protected virtual TypeSymbol SubstituteTypeParameter(TypeParameterSymbol typeSymbol) => typeSymbol;

    public virtual VariableSymbol SubstituteVariable(VariableSymbol variableSymbol) => variableSymbol;

    public virtual FunctionSymbol SubstituteFunction(FunctionSymbol functionSymbol) => functionSymbol;

    public virtual ParameterSymbol SubstituteParameter(ParameterSymbol parameterSymbol) => parameterSymbol;

    public virtual ConstantExpression SubstituteConstantParameter(ConstantParameterSymbol constantParameterSymbol) =>
        constantParameterSymbol;

    private ArrayTypeSymbol SubstituteArrayType(ArrayTypeSymbol typeSymbol)
    {
        var oldElementType = typeSymbol.ElementType;
        var elementType = SubstituteType(oldElementType);

        var oldSize = typeSymbol.Size;
        var size = SubstituteArraySize(oldSize);

        return ReferenceEquals(oldElementType, elementType) && size.SameAs(oldSize)
            ? typeSymbol
            : new ArrayTypeSymbol(elementType, size);
    }

    private NullableTypeSymbol SubstituteNullableType(NullableTypeSymbol typeSymbol)
    {
        var oldElementType = typeSymbol.ElementType;
        var elementType = SubstituteType(oldElementType);

        return ReferenceEquals(oldElementType, elementType) ? typeSymbol : new NullableTypeSymbol(elementType);
    }

    private ReferenceTypeSymbol SubstituteReferenceType(ReferenceTypeSymbol typeSymbol)
    {
        var oldReferencedType = typeSymbol.ReferencedType;
        var referencedType = SubstituteType(oldReferencedType);

        return ReferenceEquals(oldReferencedType, referencedType)
            ? typeSymbol
            : new ReferenceTypeSymbol(referencedType, typeSymbol.IsMutable, typeSymbol.PointerWidth);
    }

    private ArraySize SubstituteArraySize(ArraySize arraySize)
    {
        return arraySize switch
        {
            null or ulong => arraySize,
            IUnevaluatedExpression e => (ArraySize)e.Substitute(this),
        };
    }
}
