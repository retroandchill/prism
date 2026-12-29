using Prism.BoundTree;
using Prism.Semantic;
using Prism.Symbols.Wrapped;
using Prism.Utils;

namespace Prism.Symbols.Substituted;

internal abstract class SubstitutedVariableSymbol(
    VariableSymbol underlyingSymbol,
    SubstitutionMap map,
    ISpecializationContext context
) : WrappedVariableSymbol(underlyingSymbol)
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

    internal override BoundVariableInitializer GetBoundInitializer(CancellationToken cancellationToken = default)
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
            this,
            BoundSubstitutionRewriter.Rewrite(original.Initializer, _map, _context),
            original.Diagnostics
        );
    }

    protected override bool EqualsCore(Symbol other, SymbolCompareKind kind)
    {
        return other is SubstitutedVariableSymbol otherParam
            && OriginalDefinition.Equals(other, kind)
            && ContainingSymbol.Equals(otherParam.ContainingSymbol, kind);
    }

    public override int GetHashCode(SymbolCompareKind kind)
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
) : SubstitutedVariableSymbol(underlyingSymbol, containingFunction.SubstitutionMap.RequireNonNull(), context)
{
    public override Symbol ContainingSymbol => ContainingFunction;

    public override FunctionSymbol ContainingFunction { get; } = containingFunction;
}
