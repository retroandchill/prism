using System.Collections.Immutable;
using Prism.BoundTree;
using Prism.Compiler.Symbols;
using Prism.Semantic;
using Prism.Semantic.Symbols;
using Prism.Syntax;
using ZLinq;

namespace Prism.Compiler.Binding;

internal sealed class ConstructorSignatureBinder(
    Binder next,
    FunctionSymbol symbol,
    ConstructorDeclarationSyntax syntax
) : Binder(next)
{
    protected override SyntaxNode ScopeDesignator => syntax;
    protected override Symbol ContainingSymbol => symbol;

    private BoundExpression? _implicitReceiver;

    public override BoundExpression? TryGetImplicitReceiver()
    {
        if (_implicitReceiver is not null)
            return _implicitReceiver;

        var receiver = symbol.ReceiverType;
        if (receiver is null)
            return null;

        Interlocked.CompareExchange(
            ref _implicitReceiver,
            new BoundThisExpression(Compilation, syntax, receiver),
            null
        );
        return _implicitReceiver;
    }

    protected override void LookupLocal(
        LookupResult result,
        string name,
        int arity,
        LookupOptions options,
        bool diagnose = true
    )
    {
        foreach (var param in symbol.Parameters.AsValueEnumerable().Where(p => p.Name == name))
        {
            var singleResult = CheckViability(param, arity, options, null, diagnose);
            result.MergeEqual(singleResult);
        }
    }

    public override LabelSymbol? LookupLoopLabel(string name) => null;
}
