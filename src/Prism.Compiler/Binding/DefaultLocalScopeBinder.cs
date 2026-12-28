using System.Collections.Immutable;
using Prism.Semantic.Symbols;

namespace Prism.Binding;

internal sealed class DefaultLocalScopeBinder(Binder next) : LocalScopeBinder(next)
{
    protected override ImmutableArray<VariableSymbol> BuildLocalVariables()
    {
        return [];
    }
}
