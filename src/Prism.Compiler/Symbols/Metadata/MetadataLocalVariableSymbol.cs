using System.Collections.Immutable;
using Prism.Constants;
using Prism.Metadata.Symbols;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;
using Prism.Utils;

namespace Prism.Compiler.Symbols.Metadata;

internal sealed class MetadataLocalVariableSymbol : ILocalVariableSymbolData, ILocatableSymbolData
{
    private readonly LocalVariableDefinition _definition;
    private readonly MetadataAssemblySymbol _containingAssembly;

    public MetadataLocalVariableSymbol(LocalVariableDefinition definition, MetadataAssemblySymbol containingAssembly)
    {
        _definition = definition;
        _containingAssembly = containingAssembly;
        PublicSymbol = new VariableSymbol(this);
    }

    public VariableSymbol PublicSymbol { get; }
    ValueSymbol IValueSymbolData.PublicSymbol => PublicSymbol;
    Symbol ISymbolData.PublicSymbol => PublicSymbol;

    public TypeSymbol Type
    {
        get
        {
            return LazyComputation.LazyCompute(ref field, this, static @this =>
                @this._containingAssembly.GetReferencedType(@this._definition.Type)
            );
        }
    }

    public bool IsMutable => false;

    public Symbol ContainingSymbol => ContainingFunction;

    public string Name => _definition.Name;

    public VariableKind Kind => VariableKind.Local;
    public bool HasInitializer => false;
    public ConstantValue? ConstantValue => null;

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
