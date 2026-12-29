// @file SynthesizedFunctionBase.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using Prism.Binding;
using Prism.BoundTree;
using Prism.FlowAnalysis;

namespace Prism.Symbols.Synthesized;

internal abstract class SynthesizedFunction(Compilation declaringCompilation) : FunctionSymbol
{
    internal override Compilation DeclaringCompilation { get; } = declaringCompilation;

    internal override BoundFunctionBody GetBoundBody(CancellationToken cancellationToken = default)
    {
        var body = GenerateStatementBody(cancellationToken);
        if (body is null)
            return new BoundFunctionBody(this, null, []);

        var analysis = FunctionAnalysisBuilder.Build(this, body, BindingContext.Discarded, cancellationToken);
        return new BoundFunctionBody(this, null, body, analysis, []);
    }

    protected abstract BoundStatement? GenerateStatementBody(CancellationToken cancellationToken);
}
