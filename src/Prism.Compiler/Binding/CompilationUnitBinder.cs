using System.Collections.Immutable;
using Prism.Compiler.Symbols;
using Prism.Semantic;
using Prism.Semantic.Symbols;
using Prism.Syntax;
using ZLinq;

namespace Prism.Compiler.Binding;

internal sealed class CompilationUnitBinder(Binder next, CompilationUnitSyntax syntax) : Binder(next)
{
    private ImmutableArray<NamespaceSymbol> _usingNamespaces;

    protected override SyntaxNode ScopeDesignator => syntax;
    protected override Symbol ContainingSymbol => Compilation.GlobalNamespace;

    protected override void LookupLocal(
        LookupResult result,
        string name,
        int arity,
        LookupOptions options,
        bool diagnose = true
    )
    {
        foreach (var symbol in GetUsingNamespaces())
        {
            LookupQualifiedName(result, name, arity, symbol, options);
        }

        if (result.IsMultiViable)
            return;

        LookupQualifiedName(result, name, arity, Compilation.GlobalNamespace, options);
    }

    private ImmutableArray<NamespaceSymbol> GetUsingNamespaces()
    {
        if (!_usingNamespaces.IsDefault)
            return _usingNamespaces;

        ImmutableInterlocked.InterlockedCompareExchange(
            ref _usingNamespaces,
            BuildUsingNamespaces(syntax.Usings),
            default
        );
        return _usingNamespaces;
    }

    public override LabelSymbol? LookupLoopLabel(string name) => null;
}
