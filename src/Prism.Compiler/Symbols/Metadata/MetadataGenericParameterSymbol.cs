// @file MetadataGenericParameterSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Prism.Metadata.Symbols;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;
using Prism.Utils;

namespace Prism.Compiler.Symbols.Metadata;

internal closed class MetadataGenericParameterSymbol(
    GenericParameterDefinition definition,
    MetadataAssemblySymbol containingAssembly
) : IGenericParameterSymbolData, ILocatableSymbolData, IAttributeHolderSymbolData
{
    private ImmutableArray<AttributeData> _attributes;

    protected MetadataAssemblySymbol ContainingAssembly { get; } = containingAssembly;

    protected GenericParameterDefinition Definition { get; } = definition;

    public string Name => Definition.Name;

    public GenericParameterSymbol PublicSymbol { get; protected init; }
    Symbol ISymbolData.PublicSymbol => PublicSymbol;

    public int Ordinal => Definition.Ordinal;

    public Symbol? ContainingSymbol
    {
        get
        {
            return LazyComputation.LazyCompute(ref field, this, static @this =>
                @this.ContainingAssembly.GetGenericContainer(@this.Definition.Parent)
            );
        }
    }

    AssemblySymbol ISymbolData.ContainingAssembly => ContainingAssembly.PublicSymbol;
    public ImmutableArray<Location> Locations => ContainingAssembly.Locations;

    public ImmutableArray<AttributeData> GetAttributes()
    {
        return LazyComputation.LazyCompute(ref _attributes, this, static @this =>
            @this.ContainingAssembly.GetAttributes(@this.Definition)
        );
    }
}
