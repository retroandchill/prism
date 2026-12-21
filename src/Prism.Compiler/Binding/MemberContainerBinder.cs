using System.Collections.Immutable;
using Prism.Compiler.Binding.Semantics;
using Prism.Semantic.Symbols;
using Prism.Syntax;

namespace Prism.Compiler.Binding;

internal sealed class MemberContainerBinder(Binder next, MemberContainerSymbol container, DeclarationSyntax syntax)
    : Binder(next)
{
    protected override SyntaxNode ScopeDesignator => syntax;
    protected override Symbol ContainingSymbol => container;
    private ImmutableArray<NamespaceSymbol> _usingNamespaces;

    protected override void LookupLocal(
        LookupResult result,
        string name,
        int arity,
        LookupOptions options,
        Binder originalBinder,
        bool diagnose = true
    )
    {
        if (container is NamedTypeSymbol { GenericParameters: { IsEmpty: false } genericParameters })
        {
            // ReSharper disable once ForeachCanBePartlyConvertedToQueryUsingAnotherGetEnumerator
            foreach (var param in genericParameters)
            {
                var localResult = originalBinder.CheckViability(param, arity, options, null, diagnose);
                result.MergeEqual(localResult);
            }

            if (result.IsMultiViable)
                return;
        }

        for (Symbol? s = container; s is not null; s = s.ContainingSymbol)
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

    protected override bool CheckAccessibility(
        Symbol symbol,
        TypeSymbol? accessThroughType,
        out bool failedThroughTypeCheck
    )
    {
        if (container is not NamedTypeSymbol type)
        {
            return base.CheckAccessibility(symbol, accessThroughType, out failedThroughTypeCheck);
        }

        failedThroughTypeCheck = false;
        return AccessCheck.IsSymbolAccessible(symbol, type, accessThroughType);
    }
}
