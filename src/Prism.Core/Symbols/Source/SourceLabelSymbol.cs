// @file SourceLabelSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Prism.Binding;
using Prism.Syntax;
using Prism.Utils;

namespace Prism.Symbols.Source;

internal sealed class SourceLabelSymbol(
    Compilation compilation,
    FunctionSymbol containingFunction,
    LabeledStatementSyntax syntax
) : LabelSymbol
{
    private readonly LabeledStatementSyntax _syntax = syntax;

    internal override Compilation DeclaringCompilation { get; } = compilation;

    public override ImmutableArray<Location> Locations
    {
        get
        {
            return LazyComputation.LazyCompute(ref field, this, static @this => [@this._syntax.Identifier.Location]);
        }
    }

    public override ImmutableArray<SyntaxReference> DeclaringSyntaxReferences
    {
        get { return LazyComputation.LazyCompute(ref field, _syntax, static s => [new SyntaxReference(s)]); }
    }

    public override string Name => _syntax.Identifier.IdentifierName;

    public override FunctionSymbol ContainingFunction { get; } = containingFunction;
}
