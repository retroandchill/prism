// @file MetadataConstantParameterSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Prism.Metadata.Symbols;
using Prism.Utils;

namespace Prism.Symbols.Metadata;

internal sealed class MetadataConstantParameterSymbol(
    ConstantParameterDefinition definition,
    MetadataAssemblySymbol containingAssembly
) : ConstantParameterSymbol, IMetadataGenericParameterSymbol
{
    private ImmutableArray<AttributeData> _attributes;

    public override AssemblySymbol ContainingAssembly => _containingAssembly;

    private readonly ConstantParameterDefinition _definition = definition;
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
}
