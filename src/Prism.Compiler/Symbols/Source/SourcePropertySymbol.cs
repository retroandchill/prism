// @file SourcePropertySymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Prism.Compiler.Binding;
using Prism.Semantic.Symbols;
using Prism.Syntax;

namespace Prism.Compiler.Symbols.Source;

internal sealed class SourcePropertySymbol(
    Compilation declaringCompilation,
    MemberContainerSymbol containingSymbol,
    PropertyDeclarationSyntax syntax
) : SourcePropertySymbolBase(declaringCompilation, containingSymbol, syntax)
{
    private new PropertyDeclarationSyntax Syntax => Unsafe.As<PropertyDeclarationSyntax>(base.Syntax);

    public override string Name => Syntax.Identifier.IdentifierName;
    protected override Location NameLocation => Syntax.Identifier.Location;
    public override bool IsIndexer => false;
    public override ImmutableArray<ParameterSymbol> Parameters => [];

    protected override bool GeneratesBackingField => true;

    public override bool HasInitializer => Syntax.Initializer is not null;

    protected override void AdditionalPropertyChecks(BindingContext context)
    {
        // Not implemented
    }
}
