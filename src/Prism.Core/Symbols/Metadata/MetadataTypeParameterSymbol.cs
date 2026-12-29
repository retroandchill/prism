// @file MetadataTypeParameterSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Prism.Metadata.Symbols;
using Prism.Utils;

namespace Prism.Symbols.Metadata;

internal sealed class MetadataTypeParameterSymbol(
    TypeParameterDefinition definition,
    MetadataAssemblySymbol containingAssembly
) : TypeParameterSymbol, IMetadataGenericParameterSymbol
{
    private ImmutableArray<AttributeData> _attributes;

    public override AssemblySymbol ContainingAssembly => _containingAssembly;

    private readonly TypeParameterDefinition _definition = definition;
    private readonly MetadataAssemblySymbol _containingAssembly = containingAssembly;

    public override string Name => _definition.Name;

    public override FunctionSymbol? ContainingFunction => ContainingSymbol as FunctionSymbol;
    public override int Ordinal => _definition.Ordinal;

    public override Symbol? ContainingSymbol
    {
        get
        {
            return LazyComputation.LazyCompute(ref field, this, static @this =>
                @this._containingAssembly.GetGenericContainer(@this._definition.Parent)
            );
        }
    }

    public override ImmutableArray<Location> Locations => ContainingAssembly.Locations;

    public override ImmutableArray<AttributeData> GetAttributes()
    {
        return LazyComputation.LazyCompute(ref _attributes, this, static @this =>
            @this._containingAssembly.GetAttributes(@this._definition)
        );
    }

    public override ImmutableArray<TypeSymbol> ConstraintTypes
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this =>
            {
                return
                [
                    .. @this._definition.ConstraintTypes.Select(t => @this._containingAssembly.GetReferencedType(t)),
                ];
            }); }
    }

    public override TypeSizeKind SizeKind => TypeSizeKind.SizedByConstraint;
    public override bool IsDefaultConstructible => false;
    public override SpecialOperationKind DestructorKind => SpecialOperationKind.NonApplicable;
}
