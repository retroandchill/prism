// @file MetadataTypeParameterSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using Prism.Metadata.Symbols;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;

namespace Prism.Compiler.Symbols.Metadata;

internal sealed class MetadataTypeParameterSymbol : MetadataGenericParameterSymbol, ITypeParameterSymbolData
{
    public MetadataTypeParameterSymbol(TypeParameterDefinition definition, MetadataAssemblySymbol containingAssembly)
        : base(definition, containingAssembly)
    {
        PublicSymbol = new TypeParameterSymbol(this);
    }

    public new TypeParameterSymbol PublicSymbol
    {
        get => Unsafe.As<TypeParameterSymbol>(base.PublicSymbol.Value);
        private init => base.PublicSymbol = value;
    }

    TypeSymbol ITypeSymbolData.PublicSymbol => PublicSymbol;

    public bool IsDynamicallySized => true;
    public bool IsDefaultConstructible => false;
}
