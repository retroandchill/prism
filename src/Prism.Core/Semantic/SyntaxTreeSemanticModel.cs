// @file SyntaxTreeSemanticModel.cs
//
// @copyright Copyright (c) 2027 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Prism.Diagnostics;
using Prism.Syntax;
using Prism.Text;

namespace Prism.Semantic;

internal sealed class SyntaxTreeSemanticModel : SemanticModel
{
    public SyntaxTreeSemanticModel(Compilation compilation, SyntaxTree syntaxTree)
    {
        Compilation = compilation;
        SyntaxTree = syntaxTree;
    }

    public override Compilation Compilation { get; }
    public override SyntaxTree SyntaxTree { get; }
    public override SyntaxNode Root => SyntaxTree.Root;

    public override ImmutableArray<Diagnostic> GetDiagnostics(
        TextSpan? span = null,
        CancellationToken cancellationToken = default
    )
    {
        VerifySpanInTree(span);
        return Compilation.GetDiagnosticsForSyntaxTree(
            CompilationStage.Compile,
            SyntaxTree,
            span,
            true,
            cancellationToken
        );
    }

    private void VerifySpanInTree(TextSpan? span)
    {
        if (span is null)
            return;

        if (Root.FullSpan.Contains(span.Value))
            throw new ArgumentException("span is not contained in the syntax tree", nameof(span));
    }
}
