using System.Collections.Immutable;
using Prism.Metadata.Symbols;
using Prism.Semantic;
using Prism.Symbols.Data;
using Prism.Utils;
using ConstantValue = Prism.Semantic.Constants.ConstantValue;
using IntegerConstant = Prism.Semantic.Constants.IntegerConstant;

namespace Prism.Symbols.Metadata;

internal sealed class MetadataEnumOrdinalSymbol
    : IEnumOrdinalSymbolData,
        ILocatableSymbolData,
        IAttributeHolderSymbolData
{
    private ImmutableArray<AttributeData> _attributes;
    private readonly EnumOrdinalDefinition _definition;
    private readonly MetadataAssemblySymbol _containingAssembly;
    private PublicationOnlyValue<ConstantValue> _value;

    public MetadataEnumOrdinalSymbol(EnumOrdinalDefinition definition, MetadataAssemblySymbol containingAssembly)
    {
        _definition = definition;
        _containingAssembly = containingAssembly;
        PublicSymbol = new EnumOrdinalSymbol(this);
    }

    public EnumOrdinalSymbol PublicSymbol { get; }

    public ConstantValue Value
    {
        get { return _value.GetOrInitialize(this, static @this =>
            {
                var integerType = @this.ContainingType.EnumUnderlyingType.RequireNonNull().SpecialType;
                var integerKind = integerType.ToIntegerKind(@this._containingAssembly.PointerWidth);
                return IntegerConstant.Create(integerKind, @this._definition.Bits);
            }); }
    }

    public int Ordinal => _definition.Ordinal;

    Symbol ISymbolData.PublicSymbol => PublicSymbol;
    ValueSymbol IValueSymbolData.PublicSymbol => PublicSymbol;
    public TypeSymbol Type => ContainingType;
    public bool IsMutable => false;

    public string Name => _definition.Name;
    public ImmutableArray<Location> Locations => ContainingAssembly.Locations;

    public Symbol ContainingSymbol => ContainingType;

    public MemberContainerSymbol ContainingMemberContainer => ContainingType;

    public NamedTypeSymbol? ContainingType
    {
        get
        {
            if (field is not null)
                return field;

            Interlocked.CompareExchange(ref field, _containingAssembly.GetOrAddType(_definition.Parent), null);
            return field;
        }
    }
    public AssemblySymbol ContainingAssembly => _containingAssembly.PublicSymbol;

    public ImmutableArray<AttributeData> GetAttributes()
    {
        if (!_attributes.IsDefault)
            return _attributes;

        ImmutableInterlocked.InterlockedInitialize(ref _attributes, _containingAssembly.GetAttributes(_definition));
        return _attributes;
    }
}
