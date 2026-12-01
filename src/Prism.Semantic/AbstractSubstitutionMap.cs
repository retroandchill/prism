using System.Collections.Immutable;
using Prism.Constants;
using Prism.Semantic.Symbols;

namespace Prism.Semantic;

internal abstract class AbstractSubstitutionMap
{
    public TypeSymbol SubstituteType(TypeSymbol typeSymbol, ISpecializationContext context)
    {
        return typeSymbol switch
        {
            NamedTypeSymbol s => SubstituteNamedType(s, context),
            TypeAliasSymbol s => SubstituteTypeAlias(s, context),
            TypeParameterSymbol s => SubstituteTypeParameter(s, context),
            ArrayTypeSymbol s => SubstituteArrayType(s, context),
            NullableTypeSymbol s => SubstituteNullableType(s, context),
            ReferenceTypeSymbol s => SubstituteReferenceType(s, context),
        };
    }

    public ImmutableArray<GenericParameterSymbol> SubstituteGenericParameters(
        ImmutableArray<GenericParameterSymbol> genericParameters,
        ISpecializationContext context
    )
    {
        return [.. genericParameters.Select(x => SubstituteGenericParameter(x, context))];
    }

    private GenericParameterSymbol SubstituteGenericParameter(
        GenericParameterSymbol genericParameterSymbol,
        ISpecializationContext context
    )
    {
        // Note, these casts are safe because the only places these get used are contexts where we know we mapped
        // to a type parameter or constant parameter.
        return genericParameterSymbol switch
        {
            TypeParameterSymbol s => (TypeParameterSymbol)SubstituteTypeParameter(s, context),
            ConstantParameterSymbol c => (ConstantParameterSymbol)SubstituteConstantParameter(c),
        };
    }

    public GenericArgument SubstituteGenericArgument(GenericArgument genericArgument, ISpecializationContext context)
    {
        return genericArgument switch
        {
            TypeSymbol t => SubstituteType(t, context),
            ConstantValue => genericArgument,
            IUnevaluatedExpression e => e.Substitute(this, context),
        };
    }

    protected virtual TypeSymbol SubstituteNamedType(NamedTypeSymbol typeSymbol, ISpecializationContext context) =>
        typeSymbol;

    protected virtual TypeSymbol SubstituteTypeAlias(TypeAliasSymbol typeSymbol, ISpecializationContext context) =>
        typeSymbol;

    protected virtual TypeSymbol SubstituteTypeParameter(
        TypeParameterSymbol typeSymbol,
        ISpecializationContext context
    ) => typeSymbol;

    public virtual ConstantExpression SubstituteConstantParameter(ConstantParameterSymbol constantParameterSymbol) =>
        constantParameterSymbol;

    private ArrayTypeSymbol SubstituteArrayType(ArrayTypeSymbol typeSymbol, ISpecializationContext context)
    {
        var oldElementType = typeSymbol.ElementType;
        var elementType = SubstituteType(oldElementType, context);

        var oldSize = typeSymbol.Size;
        var size = SubstituteArraySize(oldSize, context);

        return ReferenceEquals(oldElementType, elementType) && size.SameAs(oldSize)
            ? typeSymbol
            : new ArrayTypeSymbol(elementType, size);
    }

    private NullableTypeSymbol SubstituteNullableType(NullableTypeSymbol typeSymbol, ISpecializationContext context)
    {
        var oldElementType = typeSymbol.ElementType;
        var elementType = SubstituteType(oldElementType, context);

        return ReferenceEquals(oldElementType, elementType) ? typeSymbol : new NullableTypeSymbol(elementType);
    }

    private ReferenceTypeSymbol SubstituteReferenceType(ReferenceTypeSymbol typeSymbol, ISpecializationContext context)
    {
        var oldReferencedType = typeSymbol.ReferencedType;
        var referencedType = SubstituteType(oldReferencedType, context);

        return ReferenceEquals(oldReferencedType, referencedType)
            ? typeSymbol
            : new ReferenceTypeSymbol(referencedType, typeSymbol.IsMutable, typeSymbol.PointerWidth);
    }

    private ArraySize SubstituteArraySize(ArraySize arraySize, ISpecializationContext context)
    {
        return arraySize switch
        {
            null or ulong => arraySize,
            IUnevaluatedExpression e => (ArraySize)e.Substitute(this, context),
        };
    }
}
