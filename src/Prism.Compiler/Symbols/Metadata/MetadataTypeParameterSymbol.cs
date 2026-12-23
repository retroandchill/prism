// @file MetadataTypeParameterSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Prism.Metadata.Symbols;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;
using Prism.Utils;

namespace Prism.Compiler.Symbols.Metadata;

internal sealed class MetadataTypeParameterSymbol : MetadataGenericParameterSymbol, ITypeParameterSymbolData
{
    public MetadataTypeParameterSymbol(TypeParameterDefinition definition, MetadataAssemblySymbol containingAssembly)
        : base(definition, containingAssembly)
    {
        PublicSymbol = new TypeParameterSymbol(this);
    }

    private new TypeParameterDefinition Definition => Unsafe.As<TypeParameterDefinition>(base.Definition);

    public new TypeParameterSymbol PublicSymbol
    {
        get => Unsafe.As<TypeParameterSymbol>(base.PublicSymbol.Value);
        private init => base.PublicSymbol = value;
    }

    public ImmutableArray<TypeSymbol> ConstraintTypes
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this =>
            {
                return [.. @this.Definition.ConstraintTypes.Select(t => @this.ContainingAssembly.GetReferencedType(t))];
            }); }
    }

    TypeSymbol ITypeSymbolData.PublicSymbol => PublicSymbol;

    public TypeSizeKind SizeKind => TypeSizeKind.SizedByConstraint;
    public bool IsDefaultConstructible => false;
    public SpecialOperationKind DestructorKind => SpecialOperationKind.NonApplicable;
}
