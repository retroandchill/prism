using System.Diagnostics;
using Prism.Compiler.Symbols;
using Prism.Semantic;
using Prism.Semantic.Symbols;

namespace Prism.Compiler.Binding;

internal abstract class LoopBinder(Binder next, LabelSymbol loopLabel) : LocalScopeBinder(next)
{
    protected override void LookupLocal(
        LookupResult result,
        string name,
        int arity,
        LookupOptions options,
        Binder originalBinder,
        bool diagnose = true
    )
    {
        base.LookupLocal(result, name, arity, options, originalBinder, diagnose);

        if (
            !options.Considers(LookupCandidateKinds.Label)
            || (!string.IsNullOrEmpty(name) && !name.Equals(loopLabel.Name, StringComparison.Ordinal))
        )
        {
            return;
        }

        var localResult = originalBinder.CheckViability(loopLabel, 0, options, null, diagnose);
        result.MergeEqual(localResult);
    }
}
