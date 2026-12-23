using Prism.BoundTree;
using Prism.Semantic.Symbols;
using Prism.Syntax;

namespace Prism.Compiler.Binding;

internal sealed class FunctionSignatureBinder : Binder
{
    protected override SyntaxNode ScopeDesignator => _syntax;
    protected override Symbol ContainingSymbol => _symbol;

    protected override bool IsGenericContext => _symbol.IsGeneric;

    private BoundExpression? _implicitReceiver;
    private readonly FunctionSymbol _symbol;
    private readonly DeclarationSyntax _syntax;

    public FunctionSignatureBinder(Binder next, FunctionSymbol symbol, FunctionDeclarationSyntax syntax)
        : base(next)
    {
        _symbol = symbol;
        _syntax = syntax;
    }

    public FunctionSignatureBinder(Binder next, FunctionSymbol symbol, AccessorDeclarationSyntax syntax)
        : base(next)
    {
        _symbol = symbol;
        _syntax = syntax;
    }

    public FunctionSignatureBinder(Binder next, FunctionSymbol symbol, ConstructorDeclarationSyntax syntax)
        : base(next)
    {
        _symbol = symbol;
        _syntax = syntax;
    }

    public FunctionSignatureBinder(Binder next, FunctionSymbol symbol, DestructorDeclarationSyntax syntax)
        : base(next)
    {
        _symbol = symbol;
        _syntax = syntax;
    }

    public FunctionSignatureBinder(Binder next, FunctionSymbol symbol, PropertyDeclarationSyntax syntax)
        : base(next)
    {
        _symbol = symbol;
        _syntax = syntax;
    }

    public override BoundExpression? TryGetImplicitReceiver()
    {
        if (_implicitReceiver is not null)
            return _implicitReceiver;

        var receiver = _symbol.LoweredReceiverType;
        if (receiver is null)
            return null;

        Interlocked.CompareExchange(
            ref _implicitReceiver,
            new BoundThisExpression(Compilation, _syntax, receiver),
            null
        );
        return _implicitReceiver;
    }

    protected override void LookupLocal(
        LookupResult result,
        string name,
        int arity,
        LookupOptions options,
        Binder originalBinder,
        bool diagnose = true
    )
    {
        foreach (var genericParam in _symbol.GenericParameters)
        {
            AddIfValid(genericParam);
        }

        // ReSharper disable once InvertIf
        foreach (var param in _symbol.Parameters)
        {
            AddIfValid(param);
        }

        return;

        void AddIfValid(Symbol sym)
        {
            if (sym.Name != name)
                return;

            var memberResult = originalBinder.CheckViability(sym, arity, options, null, diagnose);
            result.MergeEqual(memberResult);
        }
    }
}
