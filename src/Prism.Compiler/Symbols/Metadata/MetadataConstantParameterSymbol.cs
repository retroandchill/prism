// @file MetadataConstantParameterSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using Prism.Metadata.Symbols;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;
using Prism.Utils;

namespace Prism.Compiler.Symbols.Metadata;

internal sealed class MetadataConstantParameterSymbol : MetadataGenericParameterSymbol, IConstantParameterSymbolData
{
    public MetadataConstantParameterSymbol(
        ConstantParameterDefinition definition,
        MetadataAssemblySymbol containingAssembly
    )
        : base(definition, containingAssembly)
    {
        PublicSymbol = new ConstantParameterSymbol(this);
    }

    private new ConstantParameterDefinition Definition => Unsafe.As<ConstantParameterDefinition>(base.Definition);

    public new ConstantParameterSymbol PublicSymbol
    {
        get => Unsafe.As<ConstantParameterSymbol>(base.PublicSymbol.Value);
        private init => base.PublicSymbol = value;
    }

    ValueSymbol IValueSymbolData.PublicSymbol => PublicSymbol;

    public TypeSymbol Type
    {
        get
        {
            return LazyComputation.LazyCompute(ref field, this, static @this =>
                @this.ContainingAssembly.GetReferencedType(@this.Definition.Type)
            );
        }
    }

    public bool IsMutable => false;
}
