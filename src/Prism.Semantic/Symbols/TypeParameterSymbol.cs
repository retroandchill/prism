using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Cysharp.Text;
using Prism.Semantic.Layout;
using Prism.Semantic.Symbols.Data;
using Prism.Utils;

namespace Prism.Semantic.Symbols;

public sealed class TypeParameterSymbol : TypeSymbol
{
    internal TypeParameterSymbol(ITypeParameterSymbolData data)
        : base(data) { }

    internal new ITypeParameterSymbolData Data => Unsafe.As<ITypeParameterSymbolData>(base.Data);

    public FunctionSymbol? ContainingFunction => Data.ContainingFunction;

    public int Ordinal => Data.Ordinal;

    public override bool IsOrContainsGenericParameters => true;

    public new TypeParameterSymbol OriginalDefinition => Data.OriginalDefinition;

    public ImmutableArray<TypeSymbol> ConstraintTypes => Data.ConstraintTypes;

    internal ImmutableArray<TypeSymbol> AllEffectiveInterfaces
    {
        get
        {
            return LazyComputation.LazyCompute(ref field, this, static @this => @this.ComputeAllEffectiveInterfaces());
        }
    }

    private ImmutableArray<TypeSymbol> ComputeAllEffectiveInterfaces()
    {
        var constraintTypes = ConstraintTypes;
        if (constraintTypes.IsEmpty)
            return [];

        var builder = ImmutableArray.CreateBuilder<TypeSymbol>();
        var seen = new HashSet<TypeSymbol>();
        foreach (var constraint in constraintTypes)
        {
            var unwrappedConstraint = constraint.UnwrapTypeAlias();
            if (
                unwrappedConstraint is NamedTypeSymbol { Kind: NamedTypeKind.Concept or NamedTypeKind.Interface }
                && seen.Add(constraint)
            )
            {
                builder.Add(constraint);
            }

            foreach (var baseInterface in constraint.AllConcepts)
            {
                if (seen.Add(baseInterface))
                {
                    builder.Add(baseInterface);
                }
            }
        }

        return builder.DrainToImmutable();
    }

    public override TypeLayout GetLayout(CancellationToken cancellationToken = default)
    {
        throw new InvalidOperationException("Unspecialized generic type parameter has no layout");
    }

    protected override bool EqualsCore(TypeSymbol other, SymbolCompareKind kind)
    {
        return Equals(other as TypeParameterSymbol, kind);
    }

    private bool Equals(TypeParameterSymbol? other, SymbolCompareKind kind)
    {
        if (other is null || !OriginalDefinition.Equals(other.OriginalDefinition))
            return false;

        // We should confirm that both come from the same original definition and then compare the containing symbols
        return ContainingSymbol.RequireNonNull().Equals(other.ContainingSymbol, kind) && Ordinal == other.Ordinal;
    }

    protected override int GetHashCodeCore(SymbolCompareKind kind)
    {
        return HashCode.Combine(ContainingSymbol.RequireNonNull().GetHashCode(kind), Ordinal);
    }

    public override void WriteDisplayString(ref Utf16ValueStringBuilder builder)
    {
        builder.Append(Data.Name);
    }
}
