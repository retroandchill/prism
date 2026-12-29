// @file MetadataVariableSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Prism.BoundTree;
using Prism.Metadata.Symbols;
using Prism.Semantic.Constants;
using Prism.Utils;

namespace Prism.Symbols.Metadata;

internal sealed class MetadataVariableSymbol(VariableDefinition definition, MetadataAssemblySymbol containingAssembly)
    : VariableSymbol
{
    private ImmutableArray<AttributeData> _attributes;
    private readonly VariableDefinition _definition = definition;
    private readonly MetadataAssemblySymbol _containingAssembly = containingAssembly;
    private BoundVariableInitializer? _boundInitializer;

    public override string Name => _definition.Name;
    public override ImmutableArray<Location> Locations => _containingAssembly.Locations;

    public override Symbol ContainingSymbol => ContainingMemberContainer;

    public override MemberContainerSymbol ContainingMemberContainer
    {
        get
        {
            if (field is not null)
                return field;

            Interlocked.CompareExchange(
                ref field,
                _containingAssembly.GetOrAddMemberContainer(_definition.Parent),
                null
            );
            return field;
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

    public override bool IsMutable => false;
    public override VariableKind Kind => _definition.Kind;

    public override bool HasInitializer => _definition.Initializer is not null;

    public override ConstantValue? ConstantValue => _definition.ConstantValue;

    public override Symbol? AssociatedSymbol
    {
        get
        {
            if (field is not null)
                return field;

            if (_definition.AssociatedSymbol is null)
                return null;

            Interlocked.CompareExchange(
                ref field,
                _containingAssembly.GetOrAddProperty(_definition.AssociatedSymbol),
                null
            );
            return field;
        }
    }

    internal override BoundVariableInitializer GetBoundInitializer(CancellationToken cancellationToken = default)
    {
        return LazyComputation.LazyCompute(ref _boundInitializer, this, static @this =>
            @this._containingAssembly.GetBoundInitializer(@this, @this._definition)
        );
    }

    public override ImmutableArray<AttributeData> GetAttributes()
    {
        if (!_attributes.IsDefault)
            return _attributes;

        ImmutableInterlocked.InterlockedInitialize(ref _attributes, _containingAssembly.GetAttributes(_definition));
        return _attributes;
    }

    public override Accessibility DeclaredAccessibility => _definition.Accessibility;
    public override bool IsFileLocal => _definition.IsFileLocal;
}
