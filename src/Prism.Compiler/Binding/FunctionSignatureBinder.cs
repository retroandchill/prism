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

    protected override LookupResult LookupLocal(string name, LookupOptions options, BindingContext context)
    {
        ImmutableArray<Symbol>.Builder? builder = null;
        foreach (var genericParam in symbol.GenericParameters)
        {
            switch (genericParam)
            {
                case ConstantParameterSymbol constParam:
                    if (options.HasFlag(LookupOptions.Value))
                    {
                        AddIfValid(constParam);
                    }
                    break;
                case TypeParameterSymbol typeParam:
                    if (options.HasFlag(LookupOptions.Type))
                    {
                        AddIfValid(typeParam);
                    }
                    break;
            }
        }

        // ReSharper disable once InvertIf
        if (options.HasFlag(LookupOptions.Value))
        {
            foreach (var param in symbol.Parameters)
            {
                AddIfValid(param);
            }
        }

        return MakeLookupResult(builder?.DrainToImmutable() ?? [], options);

        void AddIfValid(Symbol sym)
        {
            if (sym.Name != name)
                return;

            builder ??= ImmutableArray.CreateBuilder<Symbol>();
            builder.Add(sym);
        }
    }

    public override LabelSymbol? LookupLoopLabel(string name, BindingContext context) => null;
}
