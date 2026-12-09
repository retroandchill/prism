using System.Collections.Immutable;
using Prism.Compiler.Semantic;
using Prism.Metadata.Symbols;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;
using Prism.Utils;

namespace Prism.Compiler.Symbols.Metadata;

internal sealed class MetadataPropertySymbol
    : IPropertySymbolData,
        ILocatableSymbolData,
        IAttributeHolderSymbolData<PropertyWellKnownAttributeData>,
        IVisibilityGuardedSymbolData
{
    private ImmutableArray<AttributeData> _attributes;
    private readonly PropertyDefinition _definition;
    private readonly MetadataAssemblySymbol _containingAssembly;

    public MetadataPropertySymbol(PropertyDefinition definition, MetadataAssemblySymbol containingAssembly)
    {
        _definition = definition;
        _containingAssembly = containingAssembly;
        PublicSymbol = new PropertySymbol(this);
    }

    public PropertySymbol PublicSymbol { get; }
    Symbol ISymbolData.PublicSymbol => PublicSymbol;
    ValueSymbol IValueSymbolData.PublicSymbol => PublicSymbol;
    public string Name => _definition.Name;
    public ImmutableArray<Location> Locations => _containingAssembly.Locations;

    public Symbol ContainingSymbol => ContainingMemberContainer;

    public MemberContainerSymbol ContainingMemberContainer
    {
        get
        {
            return LazyComputation.LazyCompute(ref field, this, static @this =>
                @this._containingAssembly.GetOrAddMemberContainer(@this._definition.Parent)
            );
        }
    }

    public AssemblySymbol ContainingAssembly => _containingAssembly.PublicSymbol;

    public TypeSymbol Type
    {
        get
        {
            if (field is not null)
                return field;

            Interlocked.CompareExchange(ref field, _containingAssembly.GetReferencedType(_definition.Type), null);
            return field;
        }
    }

    public bool IsMutable => !IsReadOnly;
    public DeclaredVisibility DeclaredVisibility => _definition.Visibility;
    public bool IsFileLocal => _definition.IsFileLocal;

    public bool IsStatic => _definition.IsStatic;
    public bool IsReadOnly => _definition is { SetMethod: null, GetMethods: not [] };

    public bool IsWriteOnly => _definition is { SetMethod: not null, GetMethods: [] };
    public bool IsIndexer => _definition.IsIndexer;
    public ImmutableArray<ParameterSymbol> Parameters
    {
        get
        {
            return LazyComputation.LazyCompute(ref field, this, static @this =>
                [.. @this._definition.Parameters.Select(@this._containingAssembly.GetOrAddParameter)]
            );
        }
    }

    public ImmutableArray<FunctionSymbol> GetMethods
    {
        get
        {
            return LazyComputation.LazyCompute(ref field, this, static @this =>
                [.. @this._definition.GetMethods.Select(@this._containingAssembly.GetOrAddFunction)]
            );
        }
    }

    public FunctionSymbol? SetMethod
    {
        get
        {
            if (field is not null)
                return field;

            if (_definition.SetMethod is null)
                return null;

            Interlocked.CompareExchange(ref field, _containingAssembly.GetOrAddFunction(_definition.SetMethod), null);
            return field;
        }
    }

    public VariableSymbol? BackingField
    {
        get
        {
            if (field is not null)
                return field;

            if (_definition.BackingField is null)
                return null;

            Interlocked.CompareExchange(
                ref field,
                _containingAssembly.GetOrAddVariable(_definition.BackingField),
                null
            );
            return field;
        }
    }

    public bool HasInitializer => BackingField?.HasInitializer ?? false;

    public PropertyWellKnownAttributeData WellKnownAttributeData =>
        LazyComputation.LazyCompute(
            ref field,
            PublicSymbol,
            WellKnownAttributeDataBuilder.BuildPropertyWellKnownAttributeData
        );

    public ImmutableArray<AttributeData> GetAttributes()
    {
        if (!_attributes.IsDefault)
            return _attributes;

        ImmutableInterlocked.InterlockedInitialize(ref _attributes, _containingAssembly.GetAttributes(_definition));
        return _attributes;
    }
}
