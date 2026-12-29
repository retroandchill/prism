using System.Collections.Immutable;
using Prism.Metadata.Symbols;
using Prism.Utils;

namespace Prism.Symbols.Metadata;

internal sealed class MetadataPropertySymbol : PropertySymbol
{
    private ImmutableArray<AttributeData> _attributes;
    private readonly PropertyDefinition _definition;
    private readonly MetadataAssemblySymbol _containingAssembly;

    public MetadataPropertySymbol(PropertyDefinition definition, MetadataAssemblySymbol containingAssembly)
    {
        _definition = definition;
        _containingAssembly = containingAssembly;
    }

    public override string Name => _definition.Name;
    public override ImmutableArray<Location> Locations => _containingAssembly.Locations;

    public override Symbol ContainingSymbol => ContainingMemberContainer;

    public override MemberContainerSymbol ContainingMemberContainer
    {
        get
        {
            return LazyComputation.LazyCompute(ref field, this, static @this =>
                @this._containingAssembly.GetOrAddMemberContainer(@this._definition.Parent)
            );
        }
    }

    public override AssemblySymbol ContainingAssembly => _containingAssembly;

    public override TypeSymbol Type
    {
        get
        {
            if (field is not null)
                return field;

            Interlocked.CompareExchange(ref field, _containingAssembly.GetReferencedType(_definition.Type), null);
            return field;
        }
    }

    public override bool IsMutable => !IsReadOnly;
    public override Accessibility DeclaredAccessibility => _definition.Accessibility;
    public override bool IsFileLocal => _definition.IsFileLocal;

    public override bool IsStatic => _definition.IsStatic;
    public override bool IsReadOnly => _definition is { SetMethod: null, GetMethods: not [] };

    public override bool IsWriteOnly => _definition is { SetMethod: not null, GetMethods: [] };
    public override bool IsIndexer => _definition.IsIndexer;
    public override ImmutableArray<ParameterSymbol> Parameters
    {
        get
        {
            return LazyComputation.LazyCompute(ref field, this, static @this =>
                [.. @this._definition.Parameters.Select(@this._containingAssembly.GetOrAddParameter)]
            );
        }
    }

    public override ImmutableArray<FunctionSymbol> GetMethods
    {
        get
        {
            return LazyComputation.LazyCompute(ref field, this, static @this =>
                [.. @this._definition.GetMethods.Select(@this._containingAssembly.GetOrAddFunction)]
            );
        }
    }

    public override FunctionSymbol? SetMethod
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

    public override VariableSymbol? BackingField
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

    public override bool HasInitializer => BackingField?.HasInitializer ?? false;

    public override ImmutableArray<AttributeData> GetAttributes()
    {
        if (!_attributes.IsDefault)
            return _attributes;

        ImmutableInterlocked.InterlockedInitialize(ref _attributes, _containingAssembly.GetAttributes(_definition));
        return _attributes;
    }
}
