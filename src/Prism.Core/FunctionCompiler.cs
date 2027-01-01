// @file FunctionCompiler.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using Prism.Binding;
using Prism.Codegen;
using Prism.Diagnostics;
using Prism.Symbols;

namespace Prism;

internal sealed class FunctionCompiler
{
    private readonly Compilation _compilation;
    private readonly IMirEmitter? _emitter;
    private readonly BindingContext _context;
    private readonly Predicate<Symbol>? _filter;
    private readonly CancellationToken _cancellationToken;

    private FunctionCompiler(
        Compilation compilation,
        IMirEmitter? emitter,
        BindingContext context,
        Predicate<Symbol>? filter,
        CancellationToken cancellationToken
    )
    {
        _compilation = compilation;
        _emitter = emitter;
        _context = context;
        _filter = filter;
        _cancellationToken = cancellationToken;
    }

    public static void CompileFunctions(
        Compilation compilation,
        IMirEmitter? emitter,
        BindingContext context,
        Predicate<Symbol>? filter,
        CancellationToken cancellationToken
    )
    {
        var compiler = new FunctionCompiler(compilation, emitter, context, filter, cancellationToken);
        compiler.CompileContainer(compilation.Assembly.GlobalNamespace);
        if (filter is null)
        {
            compiler.AddEntryPoint();
        }
    }

    private bool PassesFilter(Symbol symbol)
    {
        return _filter is null || _filter(symbol);
    }

    private void CompileContainer(MemberContainerSymbol container)
    {
        _cancellationToken.ThrowIfCancellationRequested();
        switch (container)
        {
            case NamedTypeSymbol namedType when !PassesFilter(namedType):
            case TypeAliasSymbol:
                return;
        }

        foreach (var member in container.GetMembers())
        {
            switch (member)
            {
                case VariableSymbol variableSymbol:
                    CompileVariable(variableSymbol);
                    break;
                case FunctionSymbol functionSymbol:
                    CompileFunction(functionSymbol);
                    break;
                case MemberContainerSymbol memberContainerSymbol:
                    CompileContainer(memberContainerSymbol);
                    break;
            }
        }
    }

    private void CompileVariable(VariableSymbol variableSymbol)
    {
        if (!PassesFilter(variableSymbol))
            return;

        _cancellationToken.ThrowIfCancellationRequested();

        var initializer = variableSymbol.GetBoundInitializer(_cancellationToken);
        _context.Diagnostics?.AddRange(initializer.Diagnostics);
        if (initializer.Initializer is null || initializer.HasErrors)
            return;

        _emitter?.RegisterGlobalVariable(initializer, _cancellationToken);
    }

    private void CompileFunction(FunctionSymbol functionSymbol)
    {
        if (!PassesFilter(functionSymbol))
            return;

        _cancellationToken.ThrowIfCancellationRequested();

        var body = functionSymbol.GetBoundBody(_cancellationToken);
        _context.Diagnostics?.AddRange(body.Diagnostics);
        if (body.Body is null || body.HasErrors)
            return;

        if (_emitter is null || !functionSymbol.ShouldEmit(_cancellationToken) || !functionSymbol.IsConcrete)
            return;

        _emitter.EmitFunctionBody(body, _cancellationToken);
    }

    private void AddEntryPoint()
    {
        var (entryPoint, entryPointDiagnostics) = _compilation.GetEntryPointAndDiagnostics();
        _context.Diagnostics?.AddRange(entryPointDiagnostics);
        if (entryPoint is null)
            return;
        if (!entryPointDiagnostics.Any(d => d.Severity == DiagnosticSeverity.Error))
        {
            _emitter?.RegisterEntryPoint(entryPoint);
        }
    }
}
