using System.Collections.Immutable;
using Prism.Metadata.Symbols;
using Prism.Utils;
using ConstantValue = Prism.Semantic.Constants.ConstantValue;

namespace Prism.Symbols.Metadata;

internal sealed class MetadataLocalVariableSymbol(
    LocalVariableDefinition definition,
    MetadataAssemblySymbol containingAssembly
) : VariableSymbol
{
    private readonly LocalVariableDefinition _definition = definition;
    private readonly MetadataAssemblySymbol _containingAssembly = containingAssembly;

    public override TypeSymbol Type
    {
        get
        {
            return LazyComputation.LazyCompute(ref field, this, static @this =>
                @this._containingAssembly.GetReferencedType(@this._definition.Type)
            );
        }
    }

    public override bool IsMutable => false;

    public override Symbol ContainingSymbol => ContainingFunction;

    public override string Name => _definition.Name;

    public override VariableKind Kind => VariableKind.Local;
    public override bool HasInitializer => false;
    public override ConstantValue? ConstantValue => null;

    public override FunctionSymbol ContainingFunction
    {
        get
        {
            return LazyComputation.LazyCompute(ref field, this, static @this =>
                @this._containingAssembly.GetOrAddFunction(@this._definition.Function)
            );
        }
    }

    public override ImmutableArray<Location> Locations => _containingAssembly.Locations;
}
