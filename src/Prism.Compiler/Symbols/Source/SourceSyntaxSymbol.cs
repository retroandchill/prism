// @file SourceSyntaxSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Prism.Syntax;
using Prism.Utils;

namespace Prism.Compiler.Symbols.Source;

internal abstract class SourceSyntaxSymbol(Compilation declaringCompilation, SyntaxNode syntax)
    : SourceSymbol(declaringCompilation)
{
    protected SyntaxNode Syntax { get; } = syntax;

    public sealed override ImmutableArray<Location> Locations
    {
        get
        {
            return LazyComputation.LazyCompute(ref field, this, static @this =>
                [@this.NameLocation]
            );
        }
    }

    protected abstract Location NameLocation { get; }

    public sealed override ImmutableArray<SyntaxReference> DeclaringSyntaxReferences
    {
        get
        {
            return LazyComputation.LazyCompute(ref field, Syntax, static s =>
                [new SyntaxReference(s)]
            );
        }
    }
}
