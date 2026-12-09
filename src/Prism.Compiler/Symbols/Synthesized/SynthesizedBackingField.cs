// @file SynthesizedBackingField.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Prism.Constants;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;
using Prism.Syntax;
using Prism.Utils;

namespace Prism.Compiler.Symbols.Synthesized;

internal sealed class SynthesizedBackingField : SynthesizedSymbol, IVariableSymbolData, ILocatableSymbolData
{
    private readonly PropertySymbol _underlyingProperty;

    public SynthesizedBackingField(Compilation declaringCompilation, PropertySymbol underlyingProperty)
        : base(declaringCompilation)
    {
        PublicSymbol = new VariableSymbol(this);
        _underlyingProperty = underlyingProperty;
        Name = $"<{underlyingProperty.Name}>k__BackingField";

        Kind = underlyingProperty.IsStatic switch
        {
            false => VariableKind.Instance,
            true => underlyingProperty.ContainingMemberContainer.RequireNonNull() switch
            {
                NamespaceSymbol => VariableKind.Global,
                TypeSymbol => VariableKind.Class,
            },
        };
    }

    public new VariableSymbol PublicSymbol
    {
        get => Unsafe.As<VariableSymbol>(base.PublicSymbol);
        private init => base.PublicSymbol = value;
    }
    ValueSymbol IValueSymbolData.PublicSymbol => PublicSymbol;

    public override string Name { get; }

    // We give the backing field the same locations as the property, so that member ordering is consistent
    public ImmutableArray<Location> Locations => _underlyingProperty.Locations;

    public VariableKind Kind { get; }
    public bool HasInitializer => _underlyingProperty.HasInitializer;
    public ConstantValue? ConstantValue => null;
    public Symbol AssociatedSymbol => _underlyingProperty;
    public TypeSymbol Type => _underlyingProperty.Type;
    public bool IsMutable => !_underlyingProperty.IsReadOnly;
    public override Symbol? ContainingSymbol => ContainingMemberContainer;
    public override MemberContainerSymbol? ContainingMemberContainer => _underlyingProperty.ContainingMemberContainer;
}
