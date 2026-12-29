using System.Collections.Immutable;
using Prism.Metadata.Symbols;
using Prism.Utils;

namespace Prism.Symbols.Metadata;

internal sealed class MetadataLabelSymbol(LabelDefinition definition, MetadataAssemblySymbol containingAssembly)
    : LabelSymbol
{
    private readonly LabelDefinition _definition = definition;
    private readonly MetadataAssemblySymbol _containingAssembly = containingAssembly;

    public override string Name => _definition.Name;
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
