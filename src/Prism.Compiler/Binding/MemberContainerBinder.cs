using System.Collections.Immutable;
using Prism.Compiler.Symbols;
using Prism.Semantic;
using Prism.Semantic.Symbols;
using Prism.Syntax;
using ZLinq;

namespace Prism.Compiler.Binding;

internal sealed class MemberContainerBinder(Binder next, MemberContainerSymbol symbol, DeclarationSyntax syntax)
    : Binder(next)
{
    protected override SyntaxNode ScopeDesignator => syntax;
    protected override Symbol ContainingSymbol => symbol;
    private ImmutableArray<NamespaceSymbol> _usingNamespaces;

    protected override void LookupLocal(
        LookupResult result,
        string name,
        int arity,
        LookupOptions options,
        bool diagnose = true
    )
    {
        for (Symbol? s = symbol; s is not null; s = s.ContainingSymbol)
        {
            if (s is not MemberContainerSymbol memberContainer)
                continue;

            LookupQualifiedName(result, name, arity, memberContainer, options, diagnose);
            if (result.IsMultiViable)
                return;
        }

        foreach (var s in GetUsingNamespaces())
        {
            LookupQualifiedName(result, name, arity, s, options, diagnose);
        }
    }

    private ImmutableArray<NamespaceSymbol> GetUsingNamespaces()
    {
        if (!_usingNamespaces.IsDefault)
            return _usingNamespaces;

        ImmutableInterlocked.InterlockedCompareExchange(ref _usingNamespaces, ComputeUsingNamespaces(), default);
        return _usingNamespaces;
    }

    private ImmutableArray<NamespaceSymbol> ComputeUsingNamespaces()
    {
        return syntax switch
        {
            NamespaceDeclarationSyntax ns => BuildUsingNamespaces(ns.Usings),
            _ => [],
        };
    }

    public override LabelSymbol? LookupLoopLabel(string name) => null;
}
