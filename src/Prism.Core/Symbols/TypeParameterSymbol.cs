using System.Collections.Immutable;
using Cysharp.Text;
using Prism.Semantic.Layout;
using Prism.Utils;

namespace Prism.Symbols;

public abstract class TypeParameterSymbol : TypeSymbol, IGenericParameterSymbol
{
    public abstract FunctionSymbol? ContainingFunction { get; }

    public abstract int Ordinal { get; }

    public override bool IsOrContainsGenericParameters => true;

    public new TypeParameterSymbol OriginalDefinition => GetOriginalDefinition();
    GenericParameterSymbol IGenericParameterSymbol.OriginalDefinition => OriginalDefinition;

    protected override TypeParameterSymbol GetOriginalDefinition() => this;

    public abstract ImmutableArray<TypeSymbol> ConstraintTypes { get; }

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

    public override TypeLayout? TryGetLayout(CancellationToken cancellationToken = default)
    {
        return null;
    }

    protected override bool EqualsCore(TypeSymbol other, SymbolCompareKind kind)
    {
        return Equals(other as TypeParameterSymbol, kind);
    }

    private bool Equals(TypeParameterSymbol? other, SymbolCompareKind kind)
    {
        if (other is null || !ReferenceEquals(OriginalDefinition, other.OriginalDefinition))
            return false;

        // We should confirm that both come from the same original definition and then compare the containing symbols
        return ContainingSymbol.RequireNonNull().Equals(other.ContainingSymbol, kind) && Ordinal == other.Ordinal;
    }

    public override int GetHashCode(SymbolCompareKind kind)
    {
        return HashCode.Combine(ContainingSymbol.RequireNonNull().GetHashCode(kind), Ordinal);
    }

    public override void WriteDisplayString(ref Utf16ValueStringBuilder builder)
    {
        builder.Append(Name);
    }
}
