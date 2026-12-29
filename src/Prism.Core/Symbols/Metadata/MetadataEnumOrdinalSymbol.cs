using System.Collections.Immutable;
using Prism.Metadata.Symbols;
using Prism.Semantic;
using Prism.Utils;
using ConstantValue = Prism.Semantic.Constants.ConstantValue;
using IntegerConstant = Prism.Semantic.Constants.IntegerConstant;

namespace Prism.Symbols.Metadata;

internal sealed class MetadataEnumOrdinalSymbol(
    EnumOrdinalDefinition definition,
    MetadataAssemblySymbol containingAssembly
) : EnumOrdinalSymbol
{
    private ImmutableArray<AttributeData> _attributes;
    private readonly EnumOrdinalDefinition _definition = definition;
    private readonly MetadataAssemblySymbol _containingAssembly = containingAssembly;
    private PublicationOnlyValue<ConstantValue> _value;

    public override ConstantValue Value
    {
        get { return _value.GetOrInitialize(this, static @this =>
            {
                var integerType = @this.ContainingType.EnumUnderlyingType.RequireNonNull().SpecialType;
                var integerKind = integerType.ToIntegerKind(@this._containingAssembly.PointerWidth);
                return IntegerConstant.Create(integerKind, @this._definition.Bits);
            }); }
    }

    public override int Ordinal => _definition.Ordinal;

    public override TypeSymbol Type => ContainingType;
    public override bool IsMutable => false;

    public override string Name => _definition.Name;
    public override ImmutableArray<Location> Locations => ContainingAssembly.Locations;

    public override Symbol ContainingSymbol => ContainingType;

    public override MemberContainerSymbol ContainingMemberContainer => ContainingType;

    public override NamedTypeSymbol ContainingType
    {
        get
        {
            if (field is not null)
                return field;

            Interlocked.CompareExchange(ref field, _containingAssembly.GetOrAddType(_definition.Parent), null);
            return field;
        }
    }
    public override AssemblySymbol ContainingAssembly => _containingAssembly;

    public override ImmutableArray<AttributeData> GetAttributes()
    {
        if (!_attributes.IsDefault)
            return _attributes;

        ImmutableInterlocked.InterlockedInitialize(ref _attributes, _containingAssembly.GetAttributes(_definition));
        return _attributes;
    }
}
