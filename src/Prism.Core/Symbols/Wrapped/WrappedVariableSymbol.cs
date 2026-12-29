// @file WrappedVariableSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Prism.BoundTree;
using Prism.Syntax;
using Prism.Text;
using ConstantValue = Prism.Semantic.Constants.ConstantValue;

namespace Prism.Symbols.Wrapped;

internal abstract class WrappedVariableSymbol(VariableSymbol underlyingSymbol) : VariableSymbol
{
    protected VariableSymbol UnderlyingSymbol { get; } = underlyingSymbol;

    public override string Name => UnderlyingSymbol.Name;
    public override string MetadataName => UnderlyingSymbol.MetadataName;
    public override Symbol? ContainingSymbol => UnderlyingSymbol.ContainingSymbol;

    public override ImmutableArray<Location> Locations => UnderlyingSymbol.Locations;

    public override Accessibility DeclaredAccessibility => UnderlyingSymbol.DeclaredAccessibility;
    public override bool IsFileLocal => UnderlyingSymbol.IsFileLocal;
    public override bool IsImplicitlyDeclared => UnderlyingSymbol.IsImplicitlyDeclared;

    public override bool IsDefinedInSourceTree(ISourceDocument tree, TextSpan? definedWithin)
    {
        return UnderlyingSymbol.IsDefinedInSourceTree(tree, definedWithin);
    }

    public override ImmutableArray<AttributeData> GetAttributes()
    {
        return UnderlyingSymbol.GetAttributes();
    }

    internal override Compilation? DeclaringCompilation => UnderlyingSymbol.DeclaringCompilation;
    public override ImmutableArray<SyntaxReference> DeclaringSyntaxReferences =>
        UnderlyingSymbol.DeclaringSyntaxReferences;

    protected abstract override VariableSymbol GetOriginalDefinition();

    public override TypeSymbol Type => UnderlyingSymbol.Type;
    public override bool IsMutable => UnderlyingSymbol.IsMutable;

    public override VariableKind Kind => UnderlyingSymbol.Kind;
    public override bool HasInitializer => UnderlyingSymbol.HasInitializer;
    public override ConstantValue? ConstantValue => UnderlyingSymbol.ConstantValue;

    public override Symbol? AssociatedSymbol => UnderlyingSymbol.AssociatedSymbol;

    internal override BoundVariableInitializer GetBoundInitializer(CancellationToken cancellationToken = default)
    {
        var original = UnderlyingSymbol.GetBoundInitializer(cancellationToken);
        return new BoundVariableInitializer(this, original.Initializer, original.Diagnostics);
    }
}
