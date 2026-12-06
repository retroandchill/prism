using System.Collections.Immutable;
using Prism.BoundTree;
using Prism.Semantic.Symbols;
using Prism.Syntax;

namespace Prism.Compiler.Binding;

internal sealed class FunctionSignatureBinder(Binder next, FunctionSymbol symbol, FunctionDeclarationSyntax syntax)
    : Binder(next)
{
    protected override SyntaxNode ScopeDesignator => syntax;
    protected override Symbol ContainingSymbol => symbol;

    protected override bool IsGenericContext => symbol.IsGeneric;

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
        foreach (var genericParam in symbol.GenericParameters)
        {
            AddIfValid(genericParam);
        }

        // ReSharper disable once InvertIf
        foreach (var param in symbol.Parameters)
        {
            AddIfValid(param);
        }

        return;

        void AddIfValid(Symbol sym)
        {
            if (sym.Name != name)
                return;

            var memberResult = CheckViability(sym, arity, options, null, diagnose);
            result.MergeEqual(memberResult);
        }
    }

    public override LabelSymbol? LookupLoopLabel(string name) => null;
}
