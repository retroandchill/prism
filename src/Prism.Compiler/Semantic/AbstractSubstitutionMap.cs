using System.Collections.Immutable;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using Prism.Symbols;
using ZLinq;
using ConstantValue = Prism.Semantic.Constants.ConstantValue;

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

    [return: NotNullIfNotNull(nameof(typeSymbol))]
    private NamedTypeSymbol? SubstituteNamedType(NamedTypeSymbol? typeSymbol, ISpecializationContext context)
    {
        if (typeSymbol is null)
            return null;

        var oldConstructedFrom = typeSymbol.ConstructedFrom;
        var newConstructedFrom = SubstituteTypeDeclaration(oldConstructedFrom, context);

        var oldGenericArguments = typeSymbol.GenericArguments;
        GenericArgument[]? newGenericArguments = null;

        foreach (var (i, oldArgument) in oldGenericArguments.AsValueEnumerable().Index())
        {
            var newArgument = SubstituteGenericArgument(oldArgument, context);
            if (newGenericArguments is null)
            {
                if (oldArgument == newArgument)
                {
                    continue;
                }

                newGenericArguments = new GenericArgument[oldGenericArguments.Length];
                oldGenericArguments.CopyTo(newGenericArguments, i);
            }

            newGenericArguments[i] = newArgument;
        }

        if (newGenericArguments is null && ReferenceEquals(oldConstructedFrom, newConstructedFrom))
            return typeSymbol;

        var substitutedArguments = newGenericArguments is not null
            ? ImmutableCollectionsMarshal.AsImmutableArray(newGenericArguments)
            : oldGenericArguments;
        return newConstructedFrom.ConstructIfGeneric(substitutedArguments);
    }

    protected virtual NamedTypeSymbol SubstituteTypeDeclaration(
        NamedTypeSymbol typeSymbol,
        ISpecializationContext context
    )
    {
        Debug.Assert(ReferenceEquals(typeSymbol.ConstructedFrom, typeSymbol));

        var newContainingType = SubstituteNamedType(typeSymbol.ContainingType, context);
        return newContainingType is null ? typeSymbol : CreateSubstitutedType(typeSymbol, newContainingType, context);
    }

    protected abstract NamedTypeSymbol CreateSubstitutedType(
        NamedTypeSymbol target,
        NamedTypeSymbol containingType,
        ISpecializationContext context
    );

    protected virtual TypeAliasSymbol SubstituteTypeAlias(TypeAliasSymbol typeSymbol, ISpecializationContext context) =>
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

    public ArraySize SubstituteArraySize(ArraySize arraySize, ISpecializationContext context)
    {
        return arraySize switch
        {
            null or ulong => arraySize,
            IUnevaluatedExpression e => (ArraySize)e.Substitute(this, context),
        };
    }
}
