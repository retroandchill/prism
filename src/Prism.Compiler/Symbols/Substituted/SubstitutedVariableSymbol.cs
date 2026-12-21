using Prism.BoundTree;
using Prism.BoundTree.Symbols;
using Prism.Compiler.Symbols.Wrapped;
using Prism.Semantic;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;
using Prism.Utils;

namespace Prism.Compiler.Symbols.Substituted;

internal abstract class SubstitutedVariableSymbol(
    VariableSymbol underlyingSymbol,
    SubstitutionMap map,
    ISpecializationContext context
) : WrappedVariableSymbol(underlyingSymbol), IEquatableSymbolData
{
    private readonly SubstitutionMap _map = map;
    private readonly ISpecializationContext _context = context;
    private BoundVariableInitializer? _variableInitializer;

    public abstract override Symbol ContainingSymbol { get; }

    protected sealed override VariableSymbol GetOriginalDefinition() => UnderlyingSymbol;

    public override TypeSymbol Type
    {
        get
        {
            return LazyComputation.LazyCompute(ref field, this, static @this =>
                @this._map.SubstituteType(@this.OriginalDefinition.Type, @this._context)
            );
        }
    }

    public override BoundVariableInitializer GetBoundInitializer(CancellationToken cancellationToken = default)
    {
        return LazyComputation.LazyCompute(ref _variableInitializer, (this, cancellationToken), static t =>
        {
            var (@this, cancellationToken) = t;
            return @this.ComputeVariableInitializer(cancellationToken);
        });
    }

    private BoundVariableInitializer ComputeVariableInitializer(CancellationToken cancellationToken = default)
    {
        var original = UnderlyingSymbol.GetBoundInitializer(cancellationToken);
        return new BoundVariableInitializer(
            PublicSymbol,
            BoundSubstitutionRewriter.Rewrite(original.Initializer, _map, _context),
            original.Diagnostics
        );
    }

    public bool EqualsSymbolData(ISymbolData other, SymbolCompareKind kind)
    {
        if (ReferenceEquals(this, other))
            return true;

        return other is SubstitutedParameterSymbol otherParam
            && OriginalDefinition.Equals(other.PublicSymbol, kind)
            && ContainingSymbol.Equals(otherParam.ContainingSymbol, kind);
    }

    public int GetHashCode(SymbolCompareKind kind)
    {
        return HashCode.Combine(ContainingSymbol.GetHashCode(kind), OriginalDefinition.GetHashCode(kind));
    }
}

internal sealed class SubstitutedFieldSymbol(
    NamedTypeSymbol containingType,
    VariableSymbol underlyingSymbol,
    ISpecializationContext context
) : SubstitutedVariableSymbol(underlyingSymbol, containingType.SubstitutionMap.RequireNonNull(), context)
{
    public override Symbol ContainingSymbol => ContainingType;
    public override MemberContainerSymbol ContainingMemberContainer => ContainingType;
    public override NamedTypeSymbol ContainingType { get; } = containingType;
}

internal sealed class SubstitutedLocalVariableSymbol(
    VariableSymbol underlyingSymbol,
    FunctionSymbol containingFunction,
    ISpecializationContext context
)
    : SubstitutedVariableSymbol(underlyingSymbol, containingFunction.SubstitutionMap.RequireNonNull(), context),
        ILocalVariableSymbolData
{
    public override Symbol ContainingSymbol => ContainingFunction;

    public FunctionSymbol ContainingFunction { get; } = containingFunction;
}
