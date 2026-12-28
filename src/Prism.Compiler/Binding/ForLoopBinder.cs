using System.Collections.Immutable;
using Prism.Semantic.Symbols;
using Prism.Syntax;

namespace Prism.Binding;

internal sealed class ForLoopBinder(Binder next, ForStatementSyntax syntax, LabelSymbol label) : LoopBinder(next, label)
{
    protected override SyntaxNode ScopeDesignator => syntax;

    protected override ImmutableArray<VariableSymbol> BuildLocalVariables()
    {
        return syntax.Declaration is not null ? BuildLocalVariables([syntax.Declaration], this) : [];
    }
}
