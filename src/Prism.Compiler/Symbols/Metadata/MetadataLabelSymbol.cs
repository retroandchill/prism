using System.Collections.Immutable;
using Prism.Metadata.Symbols;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;
using Prism.Utils;

namespace Prism.Compiler.Symbols.Metadata;

internal sealed class MetadataLabelSymbol : ILabelSymbolData, ILocatableSymbolData
{
    private readonly LabelDefinition _definition;
    private readonly MetadataAssemblySymbol _containingAssembly;

    public MetadataLabelSymbol(LabelDefinition definition, MetadataAssemblySymbol containingAssembly)
    {
        _definition = definition;
        _containingAssembly = containingAssembly;
        PublicSymbol = new LabelSymbol(this);
    }

    public string Name => _definition.Name;
    public LabelSymbol PublicSymbol { get; }
    Symbol ISymbolData.PublicSymbol => PublicSymbol;
    public Symbol ContainingSymbol => ContainingFunction;
    public FunctionSymbol ContainingFunction
    {
        get
        {
            return LazyComputation.LazyCompute(ref field, this, static @this =>
                @this._containingAssembly.GetOrAddFunction(@this._definition.Function)
            );
        }
    }
    public ImmutableArray<Location> Locations => _containingAssembly.Locations;
}
