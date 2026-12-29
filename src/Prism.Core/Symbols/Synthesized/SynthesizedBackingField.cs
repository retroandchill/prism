// @file SynthesizedBackingField.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Prism.Utils;
using ConstantValue = Prism.Semantic.Constants.ConstantValue;

namespace Prism.Symbols.Synthesized;

internal sealed class SynthesizedBackingField(Compilation declaringCompilation, PropertySymbol underlyingProperty)
    : VariableSymbol
{
    internal override Compilation DeclaringCompilation { get; } = declaringCompilation;

    public override string Name { get; } = $"<{underlyingProperty.Name}>k__BackingField";

    // We give the backing field the same locations as the property, so that member ordering is consistent
    public override ImmutableArray<Location> Locations => underlyingProperty.Locations;

    public override VariableKind Kind { get; } =
        underlyingProperty.IsStatic switch
        {
            false => VariableKind.Instance,
            true => underlyingProperty.ContainingMemberContainer.RequireNonNull() switch
            {
                NamespaceSymbol => VariableKind.Global,
                TypeSymbol => VariableKind.Class,
            },
        };

    public override bool HasInitializer => underlyingProperty.HasInitializer;
    public override ConstantValue? ConstantValue => null;
    public override Symbol AssociatedSymbol => underlyingProperty;
    public override TypeSymbol Type => underlyingProperty.Type;
    public override bool IsMutable => !underlyingProperty.IsReadOnly;
    public override Symbol? ContainingSymbol => ContainingMemberContainer;
    public override MemberContainerSymbol? ContainingMemberContainer => underlyingProperty.ContainingMemberContainer;
}
